// M1-16 review (ux-designer): adversarial UI state-machine tests for Sim/UI. Rapid key sequences, the
// phone and the sale panel fighting for focus, saving while hunted, Esc order through confirms, and a
// focus-stack fuzz that checks the stack/model/cursor invariants after every step.
// [Ignore("M1-16 Fx ...")] marks a required fix listed in docs/studio/wave3/M1-16.md; remove the Ignore once fixed.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Snow.Sim.Customers;
using Snow.Sim.Police;
using Snow.Sim.Story;
using Snow.Sim.Text;
using Snow.Sim.Tests.Text;
using Snow.Sim.UI;

namespace Snow.Sim.Tests.UI
{
  public class UiReviewTests
  {
    static readonly SaveGateResult Calm = SaveGateResult.Calm;
    static readonly SaveGateResult Hunted = SaveGateResult.No(UiIds.SaveBlockedStars);

    static List<InboxMessage> Inbox(params string[] from)
    {
      var s = new StoryState();
      var inbox = new Inbox(s);
      var clock = GameClock.StartAt(1, 8 * 60);
      foreach (var f in from) inbox.Add(f, "dex.open.01", clock);
      return s.Inbox;
    }

    sealed class Seq : IRandom
    {
      readonly float[] _v; int _i;
      public Seq(params float[] v) { _v = v; }
      public float Next01() => _v[_i++ % _v.Length];
      public int Range(int a, int b) => a;
    }

    sealed class FakeWallet : IWallet
    {
      public long Dirty { get; set; }
      public long Clean => 0;
      public bool TrySpend(long amount, bool cleanOnly = false) { if (amount <= 0 || amount > Dirty) return false; Dirty -= amount; return true; }
      public void Earn(long d) => Dirty += d;
      public long Launder(string m, long a) => 0;
      public void NewDay(int day) { }
    }

    static void OpenSale(UiRouter ui, StreetType type, IRandom rng = null, IWallet wallet = null)
    {
      var deal = new StreetDeal(new StreetTuning());
      var st = deal.Open(new StreetCustomer { Type = type }, "street_cut", 3, "park_west", 40, default);
      ui.Sale.Open(deal, st, new List<string> { "street_cut" }, rng ?? new Seq(0f), wallet);
      ui.SaleOpened();
    }

    /// <summary>One frame, one key.</summary>
    static UiResult Press(UiRouter ui, UiCommand c, IReadOnlyList<InboxMessage> inbox = null, SaveGateResult? gate = null)
    {
      ui.BeginFrame();
      var r = ui.Handle(c, inbox, 0, 0, gate ?? Calm);
      ui.Sync();
      return r;
    }

    static void AssertPolicy(UiRouter ui, UiLayer expected)
    {
      Assert.That(ui.Focus.Top, Is.EqualTo(expected));
      Assert.That(ui.Cursor.SameAs(CursorPolicy.For(expected)), Is.True, "cursor policy follows the top layer");
    }

    // ---- rapid key sequences ----------------------------------------------------------------------

    [Test]
    public void RapidTabEscAcrossFramesAlternatesCleanly()
    {
      var ui = new UiRouter();
      var inbox = Inbox("dex");
      Press(ui, UiCommand.Phone, inbox); AssertPolicy(ui, UiLayer.Phone);
      Press(ui, UiCommand.Phone, inbox); AssertPolicy(ui, UiLayer.Gameplay);
      Press(ui, UiCommand.Phone, inbox); AssertPolicy(ui, UiLayer.Phone);
      Assert.That(Press(ui, UiCommand.Escape, inbox).Paused, Is.False, "Esc closes the phone, never pauses from it");
      AssertPolicy(ui, UiLayer.Gameplay);
      Assert.That(Press(ui, UiCommand.Escape, inbox).Paused, Is.True);
      AssertPolicy(ui, UiLayer.Menu);
      Assert.That(Press(ui, UiCommand.Escape, inbox).Menu.Kind, Is.EqualTo(MenuIntentKind.Resume));
      AssertPolicy(ui, UiLayer.Gameplay);
      for (int i = 0; i < 20; i++) Press(ui, UiCommand.Escape, inbox);
      AssertPolicy(ui, UiLayer.Gameplay); // 20 presses = 10 pause/resume pairs
      Assert.That(ui.Focus.Depth, Is.EqualTo(1));
    }

    [Test]
    public void ManyKeysInOneFrameOnlyTheFirstTransitionLands()
    {
      var ui = new UiRouter();
      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, null, 0, 0, Calm);
      ui.Handle(UiCommand.Phone, null, 0, 0, Calm);
      ui.Handle(UiCommand.Escape, null, 0, 0, Calm);
      ui.Handle(UiCommand.Select, null, 0, 0, Calm);
      Assert.That(ui.Phone.IsOpen, Is.True);
      Assert.That(ui.Menus.IsOpen, Is.False);
      Assert.That(ui.Phone.Screen, Is.EqualTo(PhoneScreen.Home), "Select did not leak into the phone that just opened");
    }

    [Test]
    public void PausedTabDoesNotOpenThePhoneBehindTheMenu()
    {
      var ui = new UiRouter();
      Press(ui, UiCommand.Escape);
      Press(ui, UiCommand.Phone);
      Assert.That(ui.Phone.IsOpen, Is.False);
      AssertPolicy(ui, UiLayer.Menu);
    }

    [Test]
    public void EscDoesNothingOnAResultScreenAndTabIsIgnored()
    {
      var ui = new UiRouter();
      ui.ScreenShown();
      Assert.That(Press(ui, UiCommand.Escape).Paused, Is.False);
      Press(ui, UiCommand.Phone);
      AssertPolicy(ui, UiLayer.Screen);
      Assert.That(ui.Cursor.WorldRuns, Is.False);
      ui.ScreenClosed();
      AssertPolicy(ui, UiLayer.Gameplay);
    }

    // ---- phone vs sale ----------------------------------------------------------------------------

    [Test]
    public void TabDuringASaleIsIgnored()
    {
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Buyer);
      Press(ui, UiCommand.Phone);
      Assert.That(ui.Phone.IsOpen, Is.False);
      AssertPolicy(ui, UiLayer.Sale);
      Assert.That(ui.Cursor.MoveScale, Is.EqualTo(0f), "can't walk during a sale");
      Assert.That(ui.Cursor.Look, Is.True, "mouse-look stays");
    }

    [Test]
    public void SaleOpeningOverThePhoneClosesItAndBackRestoresGameplay()
    {
      var ui = new UiRouter();
      var inbox = Inbox("dex");
      Press(ui, UiCommand.Phone, inbox);
      OpenSale(ui, StreetType.Buyer);
      Assert.That(ui.Phone.IsOpen, Is.False);
      Assert.That(ui.Focus.Has(UiLayer.Phone), Is.False);
      AssertPolicy(ui, UiLayer.Sale);
      Press(ui, UiCommand.Back); // Q walks
      ui.Sale.Tick(SaleModel.OutcomeHoldSec, null, null, null);
      ui.Sync();
      AssertPolicy(ui, UiLayer.Gameplay);
    }

    [Test]
    public void PauseDuringSaleThenWalkAfterResume()
    {
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Buyer);
      Press(ui, UiCommand.Select); // Reading -> Offering
      Assert.That(Press(ui, UiCommand.Escape).Paused, Is.True);
      Press(ui, UiCommand.Select); // Resume row
      AssertPolicy(ui, UiLayer.Sale);
      Assert.That(ui.Sale.Panel, Is.EqualTo(SalePanel.Offering), "the pause menu's Select did not press the sale's E");
      Press(ui, UiCommand.Back);
      Assert.That(ui.Sale.Deal.Phase, Is.EqualTo(StreetDealPhase.Walked));
    }

    [Test]
    public void StopDuringSaleClosesItUnderneathAndRestoresPolicies()
    {
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Buyer);
      ui.StopStarted();
      AssertPolicy(ui, UiLayer.Search);
      ui.Sale.Tick(0.05f, null, new PoliceState { StopCopId = 1 }, null);
      Assert.That(ui.Sale.ClosedReasonId, Is.EqualTo(UiIds.SaleClosedSearch));
      ui.Sale.Tick(SaleModel.OutcomeHoldSec, null, null, null);
      ui.Sync();
      Assert.That(ui.Focus.Has(UiLayer.Sale), Is.False);
      AssertPolicy(ui, UiLayer.Search);
      Assert.That(Press(ui, UiCommand.Escape).Paused, Is.True, "pause works during a stop");
      Press(ui, UiCommand.Escape);
      AssertPolicy(ui, UiLayer.Search);
      ui.StopEnded();
      AssertPolicy(ui, UiLayer.Gameplay);
    }

    [Test]
    public void SalePanelArrowSpamStaysOnTheAskGrid()
    {
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Buyer);
      Press(ui, UiCommand.Select);
      for (int i = 0; i < 200; i++) Press(ui, UiCommand.Left);
      Assert.That(ui.Sale.Ask, Is.GreaterThanOrEqualTo(0));
      Assert.That(ui.Sale.Ask % 5, Is.EqualTo(0));
      for (int i = 0; i < 400; i++) Press(ui, UiCommand.Right);
      Assert.That(ui.Sale.Ask % 5, Is.EqualTo(0));
      Assert.That(ui.Sale.Deal.Rounds, Is.EqualTo(0), "moving the ask is free");
    }

    [Test]
    public void ProductCannotChangeAfterTheFirstOffer()
    {
      var ui = new UiRouter();
      var deal = new StreetDeal(new StreetTuning());
      var st = deal.Open(new StreetCustomer { Type = StreetType.Haggler }, "street_cut", 3, "park_west", 40, default);
      ui.Sale.Open(deal, st, new List<string> { "street_cut", "beach_powder" }, new Seq(0.99f, 0.5f), null, id => id == "beach_powder" ? 80 : 40);
      ui.SaleOpened();
      Press(ui, UiCommand.Down);
      Assert.That(ui.Sale.Deal.ProductId, Is.EqualTo("beach_powder"));
      Assert.That(ui.Sale.Deal.P0, Is.EqualTo(80));
      Press(ui, UiCommand.Select); Press(ui, UiCommand.Select); // offer -> countered
      Assert.That(ui.Sale.Panel, Is.EqualTo(SalePanel.Countered));
      Press(ui, UiCommand.Down);
      Assert.That(ui.Sale.Deal.ProductId, Is.EqualTo("beach_powder"), "no product swap mid-haggle");
    }

    [Test]
    [Ignore("M1-16 F1: Q during a caller's dial must close the panel (GAME_PLAN 8.1: Q walks away)")]
    public void QWhileACallerDialsLetsThePlayerWalk()
    {
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Caller, null, new FakeWallet { Dirty = 0 });
      Press(ui, UiCommand.Select); Press(ui, UiCommand.Select);
      Assert.That(ui.Sale.Panel, Is.EqualTo(SalePanel.Dialing));
      Press(ui, UiCommand.Back);
      Assert.That(ui.Sale.Panel, Is.Not.EqualTo(SalePanel.Dialing), "Q leaves the panel; the caller keeps dialling in the world");
      ui.Sale.Tick(SaleModel.OutcomeHoldSec, null, null, null);
      ui.Sync();
      Assert.That(ui.Focus.Top, Is.EqualTo(UiLayer.Gameplay), "the player can move again");
    }

    [Test]
    [Ignore("M1-16 F2: stars or damage during a caller's dial must close the panel as walked (GAME_PLAN 8.1)")]
    public void StarsWhileACallerDialsCloseThePanel()
    {
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Caller);
      ui.Sale.Select(); ui.Sale.Select();
      Assert.That(ui.Sale.Panel, Is.EqualTo(SalePanel.Dialing));
      ui.Sale.Tick(0.05f, null, new PoliceState { StarLevel = 1 }, null);
      Assert.That(ui.Sale.Panel, Is.Not.EqualTo(SalePanel.Dialing), "stars close the panel");
      var ui2 = new UiRouter();
      OpenSale(ui2, StreetType.Caller);
      ui2.Sale.Select(); ui2.Sale.Select();
      ui2.Sale.Interrupt(WalkReason.Damage);
      Assert.That(ui2.Sale.Panel, Is.Not.EqualTo(SalePanel.Dialing), "damage closes the panel");
    }

    [Test]
    public void TalkDownWithoutCashKeepsDialing()
    {
      var ui = new UiRouter();
      var w = new FakeWallet { Dirty = 5 };
      OpenSale(ui, StreetType.Caller, null, w);
      ui.Sale.Select(); ui.Sale.Select();
      ui.Sale.Select();
      Assert.That(ui.Sale.Deal.Phase, Is.EqualTo(StreetDealPhase.Dialing));
      Assert.That(w.Dirty, Is.EqualTo(5));
    }

    // ---- saving while hunted ----------------------------------------------------------------------

    [Test]
    public void SaveDuringAChaseIsGreyedEverywhere()
    {
      var ui = new UiRouter();
      Press(ui, UiCommand.Escape, null, Hunted);
      var save = ui.Menus.Items.First(i => i.Action == MenuAction.OpenSave);
      Assert.That(save.Enabled, Is.False);
      Assert.That(save.ReasonId, Is.EqualTo(UiIds.SaveBlockedStars));
      Press(ui, UiCommand.Down, null, Hunted); // Save row
      Press(ui, UiCommand.Select, null, Hunted);
      Assert.That(ui.Menus.Screen, Is.EqualTo(MenuScreen.Pause), "a greyed row does nothing");
      Press(ui, UiCommand.Escape, null, Hunted);

      // Phone: Settings/Save app, Save row.
      Press(ui, UiCommand.Phone, null, Hunted);
      Press(ui, UiCommand.Down, null, Hunted); Press(ui, UiCommand.Down, null, Hunted);
      Press(ui, UiCommand.Select, null, Hunted);
      Assert.That(ui.Phone.App, Is.EqualTo(PhoneApp.Settings));
      var r = Press(ui, UiCommand.Select, null, Hunted);
      Assert.That(r.Phone.Kind, Is.EqualTo(PhoneIntentKind.None));
      Assert.That(ui.Menus.IsOpen, Is.False);
      AssertPolicy(ui, UiLayer.Phone);
    }

    [Test]
    public void OverwriteConfirmRechecksTheGate()
    {
      var m = new MenuModel();
      m.SetSlot("slot1", true, "Day 1 · 09:00 · $40");
      m.OpenPause();
      m.Refresh(new MenuContext { Gate = Calm });
      m.Move(1); m.Select(); // Save -> slots
      Assert.That(m.Screen, Is.EqualTo(MenuScreen.Slots));
      m.Select(); // slot1 exists -> confirm
      Assert.That(m.Screen, Is.EqualTo(MenuScreen.Confirm));
      m.Refresh(new MenuContext { Gate = Hunted });
      var r = m.Select(); // Yes
      Assert.That(r.Kind, Is.EqualTo(MenuIntentKind.None), "no save once the gate closed under the confirm");
    }

    [Test]
    public void AutosaveLatchedDuringChaseRunsOnceWhenCalm()
    {
      var g = new SaveGate();
      g.RequestAutosave("pistol");
      g.RequestAutosave("dex_repaid");
      var chase = new SaveGateInput { Stars = 2, Grounded = true };
      for (int i = 0; i < 10; i++) Assert.That(g.TryTakeAutosave(chase, out _), Is.False);
      var calm = new SaveGateInput { Grounded = true };
      Assert.That(g.TryTakeAutosave(calm, out var why), Is.True);
      Assert.That(why, Is.EqualTo("dex_repaid"));
      Assert.That(g.TryTakeAutosave(calm, out _), Is.False, "one autosave, not two");
    }

    [Test]
    public void SaveGateReasonOrderIsMostUrgentFirst()
    {
      var all = new SaveGateInput { Stars = 1, InStop = true, InSale = true, InTalk = true, CallerDialing = true, RaidLive = true, Busy = true };
      Assert.That(SaveGate.Check(all).ReasonId, Is.EqualTo(UiIds.SaveBlockedStars));
      all.Stars = 0; Assert.That(SaveGate.Check(all).ReasonId, Is.EqualTo(UiIds.SaveBlockedSearch));
      all.InStop = false; Assert.That(SaveGate.Check(all).ReasonId, Is.EqualTo(UiIds.SaveBlockedSale));
      all.InSale = false; Assert.That(SaveGate.Check(all).ReasonId, Is.EqualTo(UiIds.SaveBlockedTalk));
      all.InTalk = false; Assert.That(SaveGate.Check(all).ReasonId, Is.EqualTo(UiIds.SaveBlockedCaller));
      all.CallerDialing = false; Assert.That(SaveGate.Check(all).ReasonId, Is.EqualTo(UiIds.SaveBlockedAir));
    }

    [Test]
    public void EveryUiIdHasAString()
    {
      var t = LocTable.Parse(LocTestPaths.ReadEnJson());
      var missing = typeof(UiIds).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.FieldType == typeof(string))
        .Select(f => (string)f.GetValue(null))
        .Where(id => !t.Has(id)).ToList();
      Assert.That(missing, Is.Empty);
    }

    [Test]
    [Ignore("M1-16 F3: Save slots opened from the phone are built with a default gate (Ok=false, no reason)")]
    public void PhoneSaveSlotsUseTheLiveGate()
    {
      var ui = new UiRouter();
      ui.Menus.SetSlot("slot1", false, null);
      Press(ui, UiCommand.Phone);
      Press(ui, UiCommand.Down); Press(ui, UiCommand.Down);
      Press(ui, UiCommand.Select); // Settings app
      Press(ui, UiCommand.Select); // Save row
      Assert.That(ui.Menus.Screen, Is.EqualTo(MenuScreen.Slots));
      Assert.That(ui.Menus.Items[0].Enabled, Is.True, "calm: manual slot 1 can be saved to");
      foreach (var it in ui.Menus.Items)
        if (!it.Enabled) Assert.That(it.ReasonId, Is.Not.Null, "a disabled row always says why");
    }

    [Test]
    [Ignore("M1-16 F4: UiRouter.Pause() wipes MenuContext.SecondsSinceSave, so 'last save N min ago' confirms never show")]
    public void PauseKeepsTheSaveAgeForQuitConfirms()
    {
      var ui = new UiRouter();
      ui.Menus.Refresh(new MenuContext { Gate = Calm, SecondsSinceSave = 600 });
      Press(ui, UiCommand.Escape);
      for (int i = 0; i < 4; i++) Press(ui, UiCommand.Down); // Quit to menu
      var r = Press(ui, UiCommand.Select);
      Assert.That(r.Menu.Kind, Is.EqualTo(MenuIntentKind.None));
      Assert.That(ui.Menus.Screen, Is.EqualTo(MenuScreen.Confirm));
    }

    // ---- Esc order through menus ------------------------------------------------------------------

    [Test]
    public void EscUnwindsConfirmThenPauseThenResumes()
    {
      var ui = new UiRouter();
      Press(ui, UiCommand.Escape);
      ui.Menus.Refresh(new MenuContext { Gate = Calm, SecondsSinceSave = 600 });
      for (int i = 0; i < 4; i++) Press(ui, UiCommand.Down);
      Press(ui, UiCommand.Select); // Quit to menu -> confirm
      Assert.That(ui.Menus.Screen, Is.EqualTo(MenuScreen.Confirm));
      Assert.That(Press(ui, UiCommand.Escape).Menu.Kind, Is.EqualTo(MenuIntentKind.None), "Esc on a confirm is No");
      Assert.That(ui.Menus.Screen, Is.EqualTo(MenuScreen.Pause));
      Assert.That(Press(ui, UiCommand.Escape).Menu.Kind, Is.EqualTo(MenuIntentKind.Resume));
      AssertPolicy(ui, UiLayer.Gameplay);
    }

    [Test]
    public void EscFromPhoneOpenedSlotsReturnsToThePhone()
    {
      var ui = new UiRouter();
      Press(ui, UiCommand.Phone);
      Press(ui, UiCommand.Down); Press(ui, UiCommand.Down);
      Press(ui, UiCommand.Select); // Settings app
      Press(ui, UiCommand.Down);   // Load row
      Press(ui, UiCommand.Select);
      Assert.That(ui.Menus.Screen, Is.EqualTo(MenuScreen.Slots));
      AssertPolicy(ui, UiLayer.Menu);
      Assert.That(Press(ui, UiCommand.Escape).Paused, Is.False);
      AssertPolicy(ui, UiLayer.Phone);
      Assert.That(ui.Phone.App, Is.EqualTo(PhoneApp.Settings), "back where the player was");
      Press(ui, UiCommand.Escape);
      AssertPolicy(ui, UiLayer.Gameplay);
    }

    [Test]
    public void MainMenuEscIsInertAndLoadSublistBacksOut()
    {
      var ui = new UiRouter();
      ui.Menus.SetSlot("auto_a", true, "Day 1 · 10:00 · $0");
      ui.ShowMainMenu();
      ui.BeginFrame();
      Assert.That(Press(ui, UiCommand.Escape).Menu.Kind, Is.EqualTo(MenuIntentKind.None));
      Assert.That(ui.Menus.Screen, Is.EqualTo(MenuScreen.Main));
      Press(ui, UiCommand.Down); Press(ui, UiCommand.Down); // Load
      Press(ui, UiCommand.Select);
      Assert.That(ui.Menus.Screen, Is.EqualTo(MenuScreen.Slots));
      Press(ui, UiCommand.Escape);
      Assert.That(ui.Menus.Screen, Is.EqualTo(MenuScreen.Main));
      AssertPolicy(ui, UiLayer.Menu);
    }

    [Test]
    public void SlotsAreThreeManualPlusTwoLoadOnlyAutosaves()
    {
      var m = new MenuModel();
      m.SetSlot("auto_b", true, "Day 2 · 21:40 · $612");
      m.Refresh(new MenuContext { Gate = Calm });
      m.OpenSlots(SlotMode.Save);
      Assert.That(m.Items.Select(i => i.SlotId), Is.EqualTo(new[] { "slot1", "slot2", "slot3", "auto_a", "auto_b" }));
      Assert.That(m.Items.Take(3).All(i => i.Enabled), Is.True);
      Assert.That(m.Items.Skip(3).All(i => !i.Enabled && i.ReasonId == UiIds.SlotAutoLoadOnly), Is.True);
      m.OpenSlots(SlotMode.Load);
      Assert.That(m.Items.Count(i => i.Enabled), Is.EqualTo(1));
      Assert.That(m.Items[4].SlotLabel, Is.EqualTo("Day 2 · 21:40 · $612"));
      Assert.That(m.Select().Kind, Is.EqualTo(MenuIntentKind.None), "Sel 0 is an empty slot");
    }

    // ---- unread -----------------------------------------------------------------------------------

    [Test]
    public void FlickingThePhoneOpenAndShutReadsNothing()
    {
      var ui = new UiRouter();
      var inbox = Inbox("dex", "brenda");
      for (int i = 0; i < 10; i++)
      {
        Press(ui, UiCommand.Phone, inbox);
        ui.Phone.Tick(PhoneModel.ReadDwellSec * 0.4f, inbox, ui.Reads);
        Press(ui, UiCommand.Phone, inbox);
        ui.Phone.Tick(PhoneModel.ReadDwellSec * 0.4f, inbox, ui.Reads); // closed: no dwell
      }
      Assert.That(ui.Reads.Unread(inbox), Is.EqualTo(2), "dwell resets on close");
    }

    [Test]
    public void UnreadCountHasNoStoredCounterToDrift()
    {
      var inbox = Inbox("dex", "dex", "brenda");
      var marks = new PhoneReadMarks();
      marks.MarkThreadRead(inbox, "dex");
      marks.MarkThreadRead(inbox, "dex"); // idempotent
      Assert.That(marks.Unread(inbox), Is.EqualTo(1));
      inbox.RemoveAt(inbox.FindIndex(m => m.From == "dex")); // the inbox aged a read message out
      Assert.That(marks.Unread(inbox), Is.EqualTo(1));
      marks.Prune(inbox);
      Assert.That(marks.ReadIds.Count, Is.EqualTo(1));
      var props = typeof(PhoneReadMarks).GetFields().Select(f => f.Name).ToArray();
      Assert.That(props, Is.EqualTo(new[] { "ReadIds" }), "only read marks are stored");
    }

    [Test]
    [Ignore("M1-16 F5: PhoneReadMarks are not in the save; after a load every kept text shows as unread")]
    public void ReadMarksAreSaved()
    {
      var asm = typeof(GameState).Assembly;
      bool saved = asm.GetTypes()
        .Where(t => t.Namespace != null && (t.Namespace.EndsWith(".Save") || t == typeof(GameState) || t == typeof(StoryState)))
        .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Instance))
        .Any(f => f.FieldType == typeof(PhoneReadMarks) || f.Name.IndexOf("ReadIds", StringComparison.Ordinal) >= 0
                  || f.Name.IndexOf("ReadMarks", StringComparison.Ordinal) >= 0);
      Assert.That(saved, Is.True);
    }

    // ---- HUD snapshot -----------------------------------------------------------------------------

    [Test]
    public void HotbarLockedPistolIsNeverSelected()
    {
      var gs = GameState.NewGame(1, null);
      var b = new HudSnapshotBuilder();
      var snap = b.Build(gs, new HudFacts { SelectedSlot = 1, PistolOwned = false, Ammo = 12 }, null, null);
      Assert.That(snap.Slot(1).Locked, Is.True);
      Assert.That(snap.Slot(1).Selected, Is.False);
      Assert.That(snap.Slot(1).Count, Is.EqualTo(0), "no ammo count on a locked slot");
      Assert.That(Enumerable.Range(0, HudSnapshot.HotbarSlots).Select(i => snap.Slot(i).Kind),
        Is.EqualTo(new[] { HotbarKind.Fists, HotbarKind.Pistol, HotbarKind.Bag, HotbarKind.Cash }));
    }

    [Test]
    public void HudShowsCleanOnlyOnceThereIsAny()
    {
      var gs = GameState.NewGame(1, null);
      var b = new HudSnapshotBuilder();
      var p = gs.Player(0);
      Assert.That(p, Is.Not.Null);
      p.Wallet.Dirty = 120;
      var s1 = b.Build(gs, default, null, null);
      Assert.That(s1.Dirty, Is.EqualTo(120));
      Assert.That(s1.ShowClean, Is.False);
      p.Wallet.Clean = 5;
      var s2 = b.Build(gs, default, null, null);
      Assert.That(s2.ShowClean, Is.True);
      Assert.That(s2.Slot(3).Count, Is.EqualTo(120), "cash slot counts dirty");
    }

    [Test]
    [Ignore("M1-16 F6: HUD stars ignore PlayerState.Stars while the save gate honours it (dev 'stars 2': no stars shown, save refused)")]
    public void HudStarsAgreeWithTheSaveGate()
    {
      var gs = GameState.NewGame(1, null);
      gs.Player(0).Stars = 2;
      var snap = new HudSnapshotBuilder().Build(gs, default, null, null);
      var gate = SaveGate.Check(SaveGateInput.From(gs, false, false, false, true));
      Assert.That(gate.ReasonId, Is.EqualTo(UiIds.SaveBlockedStars));
      Assert.That(snap.Stars, Is.GreaterThan(0), "if save says 'cops are after you' the HUD shows stars");
    }

    // ---- fuzz -------------------------------------------------------------------------------------

    [Test]
    public void FocusStackFuzzKeepsInvariants([Values(1, 7, 42, 1234)] int seed)
    {
      var ui = new UiRouter();
      var inbox = Inbox("dex", "brenda", "walt");
      uint x = (uint)seed * 2654435761u + 1;
      int Next(int n) { x ^= x << 13; x ^= x >> 17; x ^= x << 5; return (int)(x % (uint)n); }
      var cmds = (UiCommand[])Enum.GetValues(typeof(UiCommand));
      for (int step = 0; step < 5000; step++)
      {
        ui.BeginFrame();
        int roll = Next(20);
        bool worldRuns = ui.Cursor.WorldRuns;
        var gate = Next(3) == 0 ? Hunted : Calm;
        if (roll < 13) ui.Handle(cmds[Next(cmds.Length)], inbox, Next(4), 3, gate);
        else if (worldRuns && roll == 13 && !ui.Sale.IsOpen && ui.Focus.Top != UiLayer.Search && ui.Focus.Top != UiLayer.Screen)
          OpenSale(ui, (StreetType)Next(4), new Seq(0.3f, 0.99f, 0.5f), new FakeWallet { Dirty = 30 });
        else if (worldRuns && roll == 14) { if (ui.Focus.Has(UiLayer.Search)) ui.StopEnded(); else ui.StopStarted(); }
        else if (worldRuns && roll == 15) { if (ui.Focus.Has(UiLayer.Talk)) ui.TalkEnded(); else if (!ui.Sale.IsOpen) ui.TalkStarted(); }
        else if (worldRuns && roll == 16) { if (ui.Focus.Has(UiLayer.Screen)) ui.ScreenClosed(); else ui.ScreenShown(); }
        else if (roll == 17) { if (ui.Focus.Has(UiLayer.Screen)) ui.ScreenClosed(); }
        else if (worldRuns) ui.Sale.Tick(0.4f, null, null, null);
        if (ui.Sale.ReadyToSettle) ui.Sale.Deal.Settled = true;
        ui.Sync();

        string at = $"seed {seed} step {step}";
        Assert.That(ui.Focus[0], Is.EqualTo(UiLayer.Gameplay), at);
        var seen = new HashSet<UiLayer>();
        for (int i = 0; i < ui.Focus.Depth; i++) Assert.That(seen.Add(ui.Focus[i]), Is.True, at + " duplicate layer");
        Assert.That(ui.Focus.Has(UiLayer.Phone), Is.EqualTo(ui.Phone.IsOpen), at + " phone layer vs model");
        Assert.That(ui.Focus.Has(UiLayer.Menu), Is.EqualTo(ui.Menus.IsOpen), at + " menu layer vs model");
        Assert.That(ui.Focus.Has(UiLayer.Sale), Is.EqualTo(ui.Sale.IsOpen), at + " sale layer vs model");
        Assert.That(ui.Cursor.SameAs(CursorPolicy.For(ui.Focus.Top)), Is.True, at);
        if (ui.Phone.IsOpen) Assert.That(ui.Focus.Top == UiLayer.Phone || ui.Focus.Top == UiLayer.Menu, Is.True, at + " phone open under " + ui.Focus.Top);
      }
    }
  }
}
