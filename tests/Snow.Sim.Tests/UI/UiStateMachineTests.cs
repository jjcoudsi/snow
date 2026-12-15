// M1-16: UI state machines (Sim/UI). Done bar: Esc closes the phone before pause; unread is derived,
// never stored; the focus stack restores the cursor policy; the save gate refuses when not calm.
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Customers;
using Snow.Sim.Police;
using Snow.Sim.Story;
using Snow.Sim.UI;

namespace Snow.Sim.Tests.UI
{
  public class UiStateMachineTests
  {
    static readonly SaveGateResult Calm = SaveGateResult.Calm;

    static StoryState StoryWith(params string[] from)
    {
      var s = new StoryState();
      var inbox = new Inbox(s);
      var clock = GameClock.StartAt(1, 8 * 60);
      // Oldest first in the args so the last one is the newest message.
      foreach (var f in from) inbox.Add(f, "dex.open.01", clock);
      return s;
    }

    // ---- Esc closes the phone before pause --------------------------------------------------------

    [Test]
    public void EscClosesPhoneBeforePause()
    {
      var ui = new UiRouter();
      var inbox = StoryWith("dex").Inbox;
      ui.Handle(UiCommand.Phone, inbox, 0, 0, Calm);
      Assert.That(ui.Phone.IsOpen, Is.True);
      Assert.That(ui.Focus.Top, Is.EqualTo(UiLayer.Phone));

      ui.BeginFrame();
      var r = ui.Handle(UiCommand.Escape, inbox, 0, 0, Calm);
      Assert.That(ui.Phone.IsOpen, Is.False, "first Esc closes the phone");
      Assert.That(ui.Menus.IsOpen, Is.False, "and does not pause");
      Assert.That(r.Paused, Is.False);
      Assert.That(ui.Focus.Top, Is.EqualTo(UiLayer.Gameplay));

      ui.BeginFrame();
      r = ui.Handle(UiCommand.Escape, inbox, 0, 0, Calm);
      Assert.That(r.Paused, Is.True, "second Esc pauses");
      Assert.That(ui.Menus.Screen, Is.EqualTo(MenuScreen.Pause));
      Assert.That(ui.Focus.Top, Is.EqualTo(UiLayer.Menu));
    }

    [Test]
    public void EscFromDeepInsidePhoneClosesItOutright()
    {
      var ui = new UiRouter();
      var inbox = StoryWith("dex", "brenda").Inbox;
      ui.OpenPhone(inbox);
      Assert.That(ui.Phone.Thread, Is.Not.Null, "opens on the unread thread");
      ui.BeginFrame();
      ui.Handle(UiCommand.Escape, inbox, 0, 0, Calm);
      Assert.That(ui.Phone.IsOpen, Is.False);
      Assert.That(ui.Menus.IsOpen, Is.False);
    }

    // Playtest 2026-12-14: the log showed three "phone closed: tab" lines but not how long the phone was up.
    // Every open reports once (paired with its close), so the Runtime can log the open time.
    [Test]
    public void PhoneOpenedFiresOncePerOpenPairedWithItsClose()
    {
      var ui = new UiRouter();
      var seen = new List<string>();
      ui.PhoneOpened = () => seen.Add("open");
      ui.PhoneClosed = r => seen.Add("close:" + r);
      var inbox = StoryWith("dex").Inbox;

      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, inbox, 0, 0, Calm);
      ui.OpenPhone(inbox);  // already open: no second report
      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, inbox, 0, 0, Calm);
      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, inbox, 0, 0, Calm);
      ui.SaleOpened();
      Assert.That(seen, Is.EqualTo(new[] { "open", "close:tab", "open", "close:sale" }));
    }

    // Playtest: "Tab drops the phone and it goes back up within half a second". The router must keep the
    // phone open across idle frames, close it only for a command or an interrupt, and say why each time.
    [Test]
    public void PhoneStaysOpenAfterTabUntilSomethingClosesItAndSaysWhy()
    {
      var ui = new UiRouter();
      var reasons = new List<string>();
      ui.PhoneClosed = reasons.Add;
      var inbox = StoryWith("dex").Inbox;

      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, inbox, 0, 0, Calm);
      ui.Sync();
      Assert.That(ui.Phone.IsOpen, Is.True, "Tab opens the phone");
      for (int frame = 0; frame < 120; frame++)  // two seconds at 60 fps, the way UiDriver.Frame runs it
      {
        ui.BeginFrame();
        ui.Sync();
        ui.Handle(UiCommand.None, inbox, 0, 0, Calm);
        ui.Phone.Tick(1f / 60f, inbox, ui.Reads);  // the 0.5 s read dwell must not close anything
      }
      Assert.That(ui.Phone.IsOpen, Is.True, "nothing closes the phone on its own");
      Assert.That(ui.Focus.Top, Is.EqualTo(UiLayer.Phone));
      Assert.That(reasons, Is.Empty);

      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, inbox, 0, 0, Calm);
      Assert.That(ui.Phone.IsOpen, Is.False, "the next Tab closes it");
      Assert.That(reasons, Is.EqualTo(new[] { "tab" }));

      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, inbox, 0, 0, Calm);
      ui.SaleOpened();
      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, inbox, 0, 0, Calm);
      ui.Handle(UiCommand.Escape, inbox, 0, 0, Calm);
      ui.TalkStarted();
      ui.TalkEnded();
      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, inbox, 0, 0, Calm);
      ui.StopStarted();
      Assert.That(reasons, Is.EqualTo(new[] { "tab", "sale", "talk", "copStop" }));
      Assert.That(ui.LastPhoneCloseReason, Is.EqualTo("copStop"));

      ui.StopEnded();
      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, inbox, 0, 0, Calm);
      ui.Reset(false);
      Assert.That(reasons[reasons.Count - 1], Is.EqualTo("reset"));
      ui.ClosePhone("code");
      Assert.That(reasons.Count, Is.EqualTo(5), "closing a closed phone reports nothing");
    }

    // Playtest 2026-12-15: "phone opened (frame 4638)" then "phone closed: tab (frame 4783, open 145 frames,
    // 0.48 s)" at ~300 fps with Tab held. UiDriver feeds Tab through a PressGate and sends UiCommand.Phone only
    // when it says so. Drives the router the way UiDriver.Frame does, one Tab sample per frame.
    static int RunTab(UiRouter ui, PressGate gate, IReadOnlyList<InboxMessage> inbox, ref float t, float dt, bool pressed, bool down)
    {
      ui.BeginFrame(); ui.Sync();
      bool key = gate.Step(pressed, down, t);
      t += dt;
      if (!key) { ui.Handle(UiCommand.None, inbox, 0, 0, Calm); return 0; }
      ui.Handle(UiCommand.Phone, inbox, 0, 0, Calm);
      return 1;
    }

    [Test]
    public void HeldTabOverManyFramesTogglesThePhoneOnce()
    {
      var ui = new UiRouter(); var gate = new PressGate(); var inbox = StoryWith("dex").Inbox;
      float t = 10f, dt = 1f / 300f;
      int toggles = RunTab(ui, gate, inbox, ref t, dt, pressed: true, down: true);
      for (int f = 0; f < 900; f++) toggles += RunTab(ui, gate, inbox, ref t, dt, pressed: false, down: true);  // 3 s held
      Assert.That(toggles, Is.EqualTo(1));
      Assert.That(ui.Phone.IsOpen, Is.True, "one hold opens the phone and it stays open");
    }

    [Test]
    public void KeyRepeatBlipWhileTabIsHeldDoesNotCloseThePhone()
    {
      var ui = new UiRouter(); var gate = new PressGate(); var inbox = StoryWith("dex").Inbox;
      var reasons = new List<string>(); ui.PhoneClosed = reasons.Add;
      float t = 10f, dt = 1f / 300f;
      RunTab(ui, gate, inbox, ref t, dt, true, true);
      for (int f = 1; f < 600; f++)
      {
        // from ~0.48 s on, the held key flickers up for one frame then reads "pressed" again, every ~33 ms
        bool blipUp = f >= 145 && f % 10 == 0, repress = f >= 145 && f % 10 == 1;
        RunTab(ui, gate, inbox, ref t, dt, pressed: repress, down: !blipUp);
      }
      Assert.That(ui.Phone.IsOpen, Is.True, "repeat/resync blips are not taps");
      Assert.That(reasons, Is.Empty);
      Assert.That(gate.Rejected, Is.GreaterThan(0));
      Assert.That(gate.LastUpGap, Is.LessThan(PressGate.DefaultMinUpSec));
    }

    [Test]
    public void TwoRealTapsOpenThenCloseAndAFastTapInsideOneFrameCounts()
    {
      var ui = new UiRouter(); var gate = new PressGate(); var inbox = StoryWith("dex").Inbox;
      var reasons = new List<string>(); ui.PhoneClosed = reasons.Add;
      float t = 10f, dt = 1f / 60f;
      void Hold(int frames, bool down) { for (int i = 0; i < frames; i++) RunTab(ui, gate, inbox, ref t, dt, false, down); }

      RunTab(ui, gate, inbox, ref t, dt, true, true); Hold(5, true); Hold(12, false);  // tap, ~200 ms up
      Assert.That(ui.Phone.IsOpen, Is.True, "one tap opens");
      Hold(120, false);
      Assert.That(ui.Phone.IsOpen, Is.True, "and it stays open with no key");
      RunTab(ui, gate, inbox, ref t, dt, true, true); Hold(5, true); Hold(10, false);
      Assert.That(ui.Phone.IsOpen, Is.False, "the next tap closes it");
      Assert.That(reasons, Is.EqualTo(new[] { "tab" }));

      RunTab(ui, gate, inbox, ref t, dt, pressed: true, down: false);  // down and up inside one frame
      Assert.That(ui.Phone.IsOpen, Is.True, "a very fast tap still counts");
      Assert.That(gate.Rejected, Is.EqualTo(0));
    }

    [Test]
    public void PressGateRefusesAReleaseShorterThanTheMinimum()
    {
      var g = new PressGate(0.06f);
      Assert.That(g.Step(true, true, 0f), Is.True, "first press counts");
      Assert.That(g.Step(false, false, 0.10f), Is.False);
      Assert.That(g.Step(true, true, 0.12f), Is.False, "up 20 ms: a blip");
      Assert.That(g.RejectedThisFrame, Is.True);
      Assert.That(g.Step(false, false, 0.20f), Is.False);
      Assert.That(g.Step(true, true, 0.30f), Is.True, "up 100 ms: a tap");
      Assert.That(g.Step(true, true, 0.31f), Is.False, "pressed again while still down (up+down in one update): ignored");
      g.Reset();
      Assert.That(g.Step(false, true, 0.32f), Is.True, "after Reset a held key reads as a new press");
    }

    [Test]
    public void TransitionConsumesTheFrame()
    {
      var ui = new UiRouter();
      ui.Handle(UiCommand.Phone, null, 0, 0, Calm);
      // Same frame: the Esc must not reach the phone that just opened.
      ui.Handle(UiCommand.Escape, null, 0, 0, Calm);
      Assert.That(ui.Phone.IsOpen, Is.True);
      Assert.That(ui.Menus.IsOpen, Is.False);
    }

    [Test]
    public void PauseWorksDuringASaleAndResumeReturnsToIt()
    {
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Buyer);
      Assert.That(ui.Focus.Top, Is.EqualTo(UiLayer.Sale));
      ui.BeginFrame();
      Assert.That(ui.Handle(UiCommand.Escape, null, 0, 0, Calm).Paused, Is.True);
      ui.BeginFrame();
      var r = ui.Handle(UiCommand.Escape, null, 0, 0, Calm);
      Assert.That(r.Menu.Kind, Is.EqualTo(MenuIntentKind.Resume));
      Assert.That(ui.Focus.Top, Is.EqualTo(UiLayer.Sale));
    }

    [Test]
    public void CopStopClosesThePhone()
    {
      var ui = new UiRouter();
      ui.OpenPhone(null);
      ui.StopStarted();
      Assert.That(ui.Phone.IsOpen, Is.False);
      Assert.That(ui.Focus.Top, Is.EqualTo(UiLayer.Search));
      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, null, 0, 0, Calm);
      Assert.That(ui.Phone.IsOpen, Is.False, "Tab is ignored during a stop");
    }

    // ---- unread is derived ------------------------------------------------------------------------

    [Test]
    public void UnreadIsDerivedFromReadMarks()
    {
      var story = StoryWith("dex", "dex", "brenda");
      var marks = new PhoneReadMarks();
      Assert.That(marks.Unread(story.Inbox), Is.EqualTo(3));

      var phone = new PhoneModel();
      phone.Open(story.Inbox, marks);
      Assert.That(phone.App, Is.EqualTo(PhoneApp.Texts));
      Assert.That(phone.Thread, Is.EqualTo("brenda"), "opens on the newest unread thread");
      Assert.That(marks.Unread(story.Inbox), Is.EqualTo(3), "opening alone reads nothing (UI-05)");

      phone.Tick(PhoneModel.ReadDwellSec, story.Inbox, marks);
      Assert.That(marks.Unread(story.Inbox), Is.EqualTo(2), "only the viewed thread is read");

      // A text arriving while the thread is open is unread until the dwell passes again.
      new Inbox(story).Add("brenda", "dex.open.01", GameClock.StartAt(1, 9 * 60));
      Assert.That(marks.Unread(story.Inbox), Is.EqualTo(3));
      phone.Tick(PhoneModel.ReadDwellSec, story.Inbox, marks);
      Assert.That(marks.Unread(story.Inbox), Is.EqualTo(2));
    }

    [Test]
    public void UnreadFollowsTheInboxNotACounter()
    {
      var story = StoryWith("dex", "dex");
      var marks = new PhoneReadMarks();
      Assert.That(marks.Unread(story.Inbox), Is.EqualTo(2));
      // Messages ageing out of the inbox take their unread with them; a stored counter would go stale.
      story.Inbox.RemoveAt(0);
      Assert.That(marks.Unread(story.Inbox), Is.EqualTo(1));
      story.Inbox.Clear();
      Assert.That(marks.Unread(story.Inbox), Is.EqualTo(0));
    }

    [Test]
    public void SnapshotUnreadComesFromTheMarks()
    {
      var gs = GameState.NewGame(1, null);
      new Inbox(gs.Story).Add("dex", "dex.open.01", gs.Clock);
      gs.Story.Unread = 99; // the legacy counter is ignored
      var marks = new PhoneReadMarks();
      var b = new HudSnapshotBuilder();
      Assert.That(b.Build(gs, default, null, marks).Unread, Is.EqualTo(1));
      marks.MarkRead(gs.Story.Inbox[0].Id);
      Assert.That(b.Build(gs, default, null, marks).Unread, Is.EqualTo(0));
    }

    [Test]
    public void ReadMarksPruneToTheInbox()
    {
      var story = StoryWith("dex", "jo");
      var marks = new PhoneReadMarks();
      marks.MarkRead(story.Inbox[0].Id); marks.MarkRead(story.Inbox[1].Id); marks.MarkRead(12345);
      marks.Prune(story.Inbox);
      Assert.That(marks.ReadIds.Count, Is.EqualTo(2));
    }

    // ---- phone navigation -------------------------------------------------------------------------

    [Test]
    public void PhoneBackWalksUpThenCloses()
    {
      var story = StoryWith("dex");
      var marks = new PhoneReadMarks();
      marks.MarkThreadRead(story.Inbox, "dex");
      var p = new PhoneModel();
      p.Open(story.Inbox, marks);
      Assert.That(p.Screen, Is.EqualTo(PhoneScreen.Home), "nothing unread: opens home");
      p.Select(story.Inbox, 0, 0, Calm);                 // Texts
      p.Select(story.Inbox, 0, 0, Calm);                 // thread
      Assert.That(p.Thread, Is.EqualTo("dex"));
      Assert.That(p.Back(), Is.False); Assert.That(p.Thread, Is.Null);
      Assert.That(p.Back(), Is.False); Assert.That(p.Screen, Is.EqualTo(PhoneScreen.Home));
      Assert.That(p.Back(), Is.True); Assert.That(p.IsOpen, Is.False);
    }

    [Test]
    public void PhoneHasFiveAppsAndSaveGreysOut()
    {
      var p = new PhoneModel();
      p.Open(null, new PhoneReadMarks());
      p.Move(1, 2, 0); // right, then two rows down: clamps to the last app
      Assert.That(p.HomeSel, Is.EqualTo(4));
      p.Select(null, 0, 0, Calm);
      Assert.That(p.App, Is.EqualTo(PhoneApp.Settings));
      Assert.That(p.Select(null, 0, 0, SaveGateResult.No(UiIds.SaveBlockedStars)).Kind, Is.EqualTo(PhoneIntentKind.None));
      Assert.That(p.Select(null, 0, 0, Calm).Kind, Is.EqualTo(PhoneIntentKind.OpenSave));
      Assert.That(PhoneModel.AppLabelId(PhoneApp.Stash), Is.EqualTo("ui.phone.app.stash"));
    }

    [Test]
    public void MapSelectionClampsWhenJobsVanish()
    {
      var p = new PhoneModel();
      p.Open(null, new PhoneReadMarks());
      p.Move(1, 0, 0); p.Select(null, 3, 0, Calm); // Map
      p.Move(0, 5, 3);
      Assert.That(p.JobSel, Is.EqualTo(2));
      p.ClampLists(0, 1, 0);
      Assert.That(p.JobSel, Is.EqualTo(0));
      var it = p.Select(null, 1, 0, Calm);
      Assert.That(it.Kind, Is.EqualTo(PhoneIntentKind.SetWaypoint));
      Assert.That(it.Index, Is.EqualTo(0));
    }

    // ---- focus stack and cursor policy ------------------------------------------------------------

    [Test]
    public void FocusStackRestoresCursorPolicy()
    {
      var f = new FocusStack();
      Assert.That(f.Cursor.SameAs(CursorPolicy.Gameplay));
      f.Push(UiLayer.Phone);
      var phone = f.Cursor;
      Assert.That(phone.LockCursor, Is.True);
      Assert.That(phone.Look, Is.True, "mouse-look stays live on the phone");
      Assert.That(phone.MoveScale, Is.EqualTo(0.6f));
      Assert.That(phone.Sprint, Is.False);

      f.Push(UiLayer.Menu);
      Assert.That(f.Cursor.LockCursor, Is.False);
      Assert.That(f.Cursor.CursorVisible, Is.True);
      Assert.That(f.Cursor.WorldRuns, Is.False);

      f.Pop();
      Assert.That(f.Cursor.SameAs(phone), "popping the menu restores the phone's policy");
      f.Pop();
      Assert.That(f.Cursor.SameAs(CursorPolicy.Gameplay));
      Assert.That(f.Pop(), Is.EqualTo(UiLayer.Gameplay), "gameplay never pops");
      Assert.That(f.Depth, Is.EqualTo(1));
    }

    [Test]
    public void RemovingALowerLayerKeepsTheTopPolicy()
    {
      var f = new FocusStack();
      f.Push(UiLayer.Sale); f.Push(UiLayer.Menu);
      f.Remove(UiLayer.Sale); // sale interrupted while paused
      Assert.That(f.Cursor.SameAs(CursorPolicy.Menu));
      f.Pop();
      Assert.That(f.Cursor.SameAs(CursorPolicy.Gameplay));
    }

    // ---- save gate --------------------------------------------------------------------------------

    static SaveGateInput CalmInput() => new SaveGateInput { Grounded = true };

    [Test]
    public void SaveGateRefusesWhenNotCalm()
    {
      Assert.That(SaveGate.Check(CalmInput()).Ok, Is.True);
      void No(SaveGateInput i, string reason)
      {
        var r = SaveGate.Check(i);
        Assert.That(r.Ok, Is.False, reason);
        Assert.That(r.ReasonId, Is.EqualTo(reason));
      }
      var i1 = CalmInput(); i1.Stars = 1; No(i1, UiIds.SaveBlockedStars);
      var i2 = CalmInput(); i2.Searching = true; No(i2, UiIds.SaveBlockedSearch);
      var i3 = CalmInput(); i3.InStop = true; No(i3, UiIds.SaveBlockedSearch);
      var i4 = CalmInput(); i4.InSale = true; No(i4, UiIds.SaveBlockedSale);
      var i5 = CalmInput(); i5.InTalk = true; No(i5, UiIds.SaveBlockedTalk);
      var i6 = CalmInput(); i6.CallerDialing = true; No(i6, UiIds.SaveBlockedCaller);
      var i7 = CalmInput(); i7.Grounded = false; No(i7, UiIds.SaveBlockedAir);
      var i8 = CalmInput(); i8.Stars = 2; i8.InSale = true; No(i8, UiIds.SaveBlockedStars); // most urgent first
    }

    [Test]
    public void SaveGateReadsPoliceState()
    {
      var gs = GameState.NewGame(1, null);
      Assert.That(SaveGate.Check(SaveGateInput.From(gs, false, false, false, true)).Ok, Is.True);
      gs.Police.StarLevel = 1;
      Assert.That(SaveGate.Check(SaveGateInput.From(gs, false, false, false, true)).ReasonId, Is.EqualTo(UiIds.SaveBlockedStars));
      gs.Police.StarLevel = 0; gs.Police.StopCopId = 4;
      Assert.That(SaveGate.Check(SaveGateInput.From(gs, false, false, false, true)).ReasonId, Is.EqualTo(UiIds.SaveBlockedSearch));
      gs.Police.StopCopId = -1; gs.Story.Phase = RunPhase.Summary;
      Assert.That(SaveGate.Check(SaveGateInput.From(gs, false, false, false, true)).Ok, Is.False);
    }

    [Test]
    public void AutosaveWaitsForCalm()
    {
      var g = new SaveGate();
      g.RequestAutosave("dex_repaid");
      var hot = CalmInput(); hot.Stars = 1;
      Assert.That(g.TryTakeAutosave(hot, out _), Is.False);
      Assert.That(g.PendingAutosave, Is.EqualTo("dex_repaid"));
      Assert.That(g.TryTakeAutosave(CalmInput(), out var why), Is.True);
      Assert.That(why, Is.EqualTo("dex_repaid"));
      Assert.That(g.TryTakeAutosave(CalmInput(), out _), Is.False, "runs once");
    }

    [Test]
    public void PauseSaveRowGreysOutWithReason()
    {
      var m = new MenuModel();
      m.OpenPause();
      m.Refresh(new MenuContext { Gate = SaveGateResult.No(UiIds.SaveBlockedStars) });
      var save = m.Items[1];
      Assert.That(save.LabelId, Is.EqualTo(UiIds.PauseSave));
      Assert.That(save.Enabled, Is.False);
      Assert.That(save.ReasonId, Is.EqualTo(UiIds.SaveBlockedStars));
      m.Move(1);
      Assert.That(m.Select().Kind, Is.EqualTo(MenuIntentKind.None));
      Assert.That(m.Screen, Is.EqualTo(MenuScreen.Pause));
    }

    // ---- menus ------------------------------------------------------------------------------------

    [Test]
    public void SaveToExistingSlotAsksToOverwrite()
    {
      var m = new MenuModel();
      m.SetSlot("slot1", true, "Day 2 · 21:40 · $612");
      m.OpenPause(); m.Refresh(new MenuContext { Gate = Calm });
      m.Move(1); m.Select(); // Save → slots
      Assert.That(m.Screen, Is.EqualTo(MenuScreen.Slots));
      Assert.That(m.Items.Count, Is.EqualTo(5), "3 manual + 2 autosaves");
      Assert.That(m.Items[3].Enabled, Is.False, "autosaves are load-only");
      Assert.That(m.Select().Kind, Is.EqualTo(MenuIntentKind.None));
      Assert.That(m.Screen, Is.EqualTo(MenuScreen.Confirm));
      Assert.That(m.ConfirmId, Is.EqualTo(UiIds.SaveOverwrite));
      var it = m.Select(); // Yes
      Assert.That(it.Kind, Is.EqualTo(MenuIntentKind.Save));
      Assert.That(it.SlotId, Is.EqualTo("slot1"));
    }

    [Test]
    public void MainMenuNeedsASaveToContinue()
    {
      var m = new MenuModel();
      m.OpenMain();
      Assert.That(m.Items[0].Enabled, Is.False);
      Assert.That(m.Items[0].ReasonId, Is.EqualTo(UiIds.LoadNone));
      m.SetSlot("auto_a", true, "Day 1 · 09:00 · $0");
      Assert.That(m.Items[0].Enabled, Is.True);
      Assert.That(m.Select().Kind, Is.EqualTo(MenuIntentKind.Continue));
      Assert.That(m.Back().Kind, Is.EqualTo(MenuIntentKind.None), "Esc on the title does nothing");
    }

    [Test]
    public void QuitAfterUnsavedPlayConfirms()
    {
      var m = new MenuModel();
      m.OpenPause(); m.Refresh(new MenuContext { Gate = Calm, SecondsSinceSave = 300 });
      m.Move(4);
      Assert.That(m.Items[m.Sel].Action, Is.EqualTo(MenuAction.QuitToMenu));
      Assert.That(m.Select().Kind, Is.EqualTo(MenuIntentKind.None));
      Assert.That(m.ConfirmId, Is.EqualTo(UiIds.QuitMenuConfirm));
      m.Move(1); m.Select(); // No
      Assert.That(m.Screen, Is.EqualTo(MenuScreen.Pause));
    }

    // ---- sale panel -------------------------------------------------------------------------------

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

    static StreetDeal OpenSale(UiRouter ui, StreetType type, IRandom rng = null, IWallet wallet = null)
    {
      var deal = new StreetDeal(new StreetTuning());
      var st = deal.Open(new StreetCustomer { Type = type }, "street_cut", 3, "park_west", 40, default);
      ui.Sale.Open(deal, st, new List<string> { "street_cut" }, rng ?? new Seq(0f), wallet);
      ui.SaleOpened();
      return deal;
    }

    [Test]
    public void SaleReadOfferSellSettleClose()
    {
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Buyer, new Seq(0f));
      Assert.That(ui.Sale.Panel, Is.EqualTo(SalePanel.Reading));
      ui.BeginFrame(); ui.Handle(UiCommand.Select, null, 0, 0, Calm);
      Assert.That(ui.Sale.Panel, Is.EqualTo(SalePanel.Offering));
      ui.BeginFrame(); ui.Handle(UiCommand.Select, null, 0, 0, Calm);
      Assert.That(ui.Sale.Deal.Phase, Is.EqualTo(StreetDealPhase.Sold));
      Assert.That(ui.Sale.Panel, Is.EqualTo(SalePanel.Outcome));
      Assert.That(ui.Sale.ReadyToSettle, Is.True);
      ui.Sale.Tick(5f, null, null, null);
      Assert.That(ui.Sale.IsOpen, Is.True, "holds until settled");
      ui.Sale.Deal.Settled = true;
      ui.Sale.Tick(SaleModel.OutcomeHoldSec, null, null, null);
      ui.Sync();
      Assert.That(ui.Sale.IsOpen, Is.False);
      Assert.That(ui.Focus.Top, Is.EqualTo(UiLayer.Gameplay));
    }

    [Test]
    public void SaleCounterIsTakenWithE()
    {
      var ui = new UiRouter();
      // Refuse (roll 0.99), counter u = 0.5 → P0 * 0.95 = 38, below the $40 ask.
      OpenSale(ui, StreetType.Haggler, new Seq(0.99f, 0.5f));
      ui.Sale.Select(); ui.Sale.Select();
      Assert.That(ui.Sale.Panel, Is.EqualTo(SalePanel.Countered));
      Assert.That(ui.Sale.Ask, Is.EqualTo(ui.Sale.Deal.Counter));
      Assert.That(ui.Sale.Patience, Is.EqualTo(2));
      ui.Sale.Select();
      Assert.That(ui.Sale.Deal.Phase, Is.EqualTo(StreetDealPhase.Sold));
      Assert.That(ui.Sale.Deal.Price, Is.EqualTo(ui.Sale.Deal.Counter));
    }

    [Test]
    public void SaleClosesAsWalkedWhenStarsAppear()
    {
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Buyer);
      var police = new PoliceState { StarLevel = 1 };
      ui.Sale.Tick(0.05f, null, police, null);
      Assert.That(ui.Sale.Deal.Phase, Is.EqualTo(StreetDealPhase.Walked));
      Assert.That(ui.Sale.ClosedReasonId, Is.EqualTo(UiIds.SaleClosedStars));
    }

    [Test]
    public void SaleQWalksAwayAndCallerCanBeTalkedDown()
    {
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Buyer);
      ui.BeginFrame(); ui.Handle(UiCommand.Back, null, 0, 0, Calm);
      Assert.That(ui.Sale.Deal.Phase, Is.EqualTo(StreetDealPhase.Walked));

      var ui2 = new UiRouter();
      var w = new FakeWallet { Dirty = 50 };
      OpenSale(ui2, StreetType.Caller, null, w);
      ui2.Sale.Select(); ui2.Sale.Select();
      Assert.That(ui2.Sale.Panel, Is.EqualTo(SalePanel.Dialing));
      ui2.Sale.Select();
      Assert.That(ui2.Sale.Deal.Phase, Is.EqualTo(StreetDealPhase.TalkedDown));
      Assert.That(w.Dirty, Is.EqualTo(40));
    }

    [Test]
    public void RobberHandsFocusBackAtOnce()
    {
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Robber);
      Assert.That(ui.Sale.IsOpen, Is.False);
      Assert.That(ui.Focus.Top, Is.EqualTo(UiLayer.Gameplay));
    }

    // ---- notes and snapshot -----------------------------------------------------------------------

    [Test]
    public void NotesCapAtThreeAndNeverPushOutAlerts()
    {
      var n = new NoteFeed();
      n.Push("note.wanted", NoteKind.Alert);
      n.Push("a"); n.Push("b"); n.Push("c");
      Assert.That(n.Notes.Count, Is.EqualTo(3));
      bool hasAlert = false;
      foreach (var x in n.Notes) hasAlert |= x.Id == "note.wanted";
      Assert.That(hasAlert, Is.True);
      n.Push("c");
      Assert.That(n.Notes[0].Count, Is.EqualTo(2), "same id within 1 s merges");
    }

    [Test]
    public void SnapshotHotbarCopEyesAndStars()
    {
      var gs = GameState.NewGame(1, null);
      gs.Players[0].Wallet.Dirty = 612;
      gs.Police.StarLevel = 2; gs.Police.Searching = true; gs.Police.HideE = 9f; gs.Police.Known = 0.7f;
      gs.Police.Cops.Add(new CopRecord { Id = 1, Mode = CopMode.Patrol, Sees = true, Awareness = 50f });
      gs.Police.Cops.Add(new CopRecord { Id = 2, Mode = CopMode.Hostile, Sees = false });
      gs.Police.Cops.Add(new CopRecord { Id = 3, Mode = CopMode.Patrol, Sees = false });
      var snap = new HudSnapshotBuilder().Build(gs, new HudFacts { SelectedSlot = 1, PistolOwned = false }, null, null);

      Assert.That(snap.Dirty, Is.EqualTo(612));
      Assert.That(snap.ShowClean, Is.False);
      Assert.That(snap.Stars, Is.EqualTo(2));
      Assert.That(snap.StarsGrey, Is.True);
      Assert.That(snap.Hide01, Is.EqualTo(0.5f).Within(1e-5f)); // 9 / 18
      Assert.That(snap.KnownActive, Is.True);
      Assert.That(snap.Eyes.Count, Is.EqualTo(2));
      Assert.That(snap.Eyes[0].State, Is.EqualTo(EyeState.Noticing));
      Assert.That(snap.Eyes[0].Fill01, Is.EqualTo(0.5f).Within(1e-5f));
      Assert.That(snap.Eyes[1].State, Is.EqualTo(EyeState.Lost));
      Assert.That(snap.Slot(1).Locked, Is.True);
      Assert.That(snap.Slot(1).Selected, Is.False, "a locked slot can't be selected");
      Assert.That(snap.Slot(1).LabelId, Is.EqualTo(UiIds.HotbarLocked));
      Assert.That(snap.Slot(2).Empty, Is.True);
      Assert.That(snap.Slot(3).Count, Is.EqualTo(612));
    }

    [Test]
    public void SnapshotChipsCompassSavedDiscAndKnownTimeLeft()
    {
      var gs = GameState.NewGame(1, null);
      gs.Police.Known = 0.5f;
      gs.Police.Cops.Add(new CopRecord { Id = 1, Mode = CopMode.Patrol, Sees = true, Awareness = 80f });
      var f = new HudFacts
      {
        ProductInHand = true, Sprinting = true, SeenDealing = true,
        PlayerPos = new V3(0, 0, 0), HasObjectiveTarget = true, ObjectiveTarget = new V3(3, 0, 4),
        SavedThisSession = true, SecondsSinceSaved = 0.5f,
      };
      var snap = new HudSnapshotBuilder().Build(gs, f, null, null);
      Assert.That(snap.ChipCount, Is.EqualTo(2), "at most two chips");
      Assert.That(snap.Chip(0), Is.EqualTo(ReasonChip.SeenDealing));
      Assert.That(snap.Chip(1), Is.EqualTo(ReasonChip.ProductInHand));
      Assert.That(snap.TopFill01, Is.EqualTo(0.8f).Within(1e-5f));
      Assert.That(snap.Compass.HasTarget, Is.True);
      Assert.That(snap.Compass.Distance, Is.EqualTo(5f).Within(1e-4f));
      Assert.That(snap.SavedDisc, Is.True);
      Assert.That(snap.KnownSecondsLeft, Is.EqualTo(0.5f / new PerceptionTuning().KnownFadePerSec).Within(0.01f));

      gs.Police.Cops[0].Sees = false; gs.Police.Cops[0].Awareness = 0f; // meter drained: no eye filling
      f.SecondsSinceSaved = 5f;
      snap = new HudSnapshotBuilder().Build(gs, f, null, null);
      Assert.That(snap.ChipCount, Is.EqualTo(0), "no chips when no eye is filling");
      Assert.That(snap.SavedDisc, Is.False);
      Assert.That(new HudSnapshotBuilder().Build(gs, default, null, null).SavedDisc, Is.False, "no disc before any save");
    }

    [Test]
    public void CallerKeepsDiallingAfterQButThePanelCloses()
    {
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Caller);
      ui.Sale.Select(); ui.Sale.Select();
      ui.Sale.Interrupt(WalkReason.Damage);
      Assert.That(ui.Sale.IsOpen, Is.False);
      Assert.That(ui.Sale.CallerStillDialing, Is.True);
      Assert.That(ui.Sale.ClosedReasonId, Is.EqualTo(UiIds.SaleClosedHurt));
    }

    [Test]
    public void MenuSetSelAndConfirmSlotId()
    {
      var m = new MenuModel();
      m.SetSlot("slot2", true, "Day 1 · 09:00 · $0");
      m.OpenSlots(SlotMode.Save); m.Refresh(new MenuContext { Gate = Calm });
      m.SetSel(99);
      Assert.That(m.Sel, Is.EqualTo(4), "clamped");
      m.SetSel(1);
      Assert.That(m.ConfirmSlotId, Is.Null);
      m.Select();
      Assert.That(m.Screen, Is.EqualTo(MenuScreen.Confirm));
      Assert.That(m.ConfirmSlotId, Is.EqualTo("slot2"));
    }

    [Test]
    public void SaleExposesAskStepAndTalkDownCost()
    {
      var ui = new UiRouter();
      Assert.That(ui.Sale.AskStep, Is.EqualTo(0));
      OpenSale(ui, StreetType.Caller);
      var t = new StreetTuning();
      Assert.That(ui.Sale.AskStep, Is.EqualTo(t.AskStep));
      Assert.That(ui.Sale.TalkDownCost, Is.EqualTo(t.CallerTalkDownCost));
    }

    [Test]
    public void SnapshotCarriesTheNoteFeed()
    {
      var gs = GameState.NewGame(1, null);
      var feed = new NoteFeed();
      feed.Push("note.wanted", NoteKind.Alert);
      feed.Push("dex.open.01", NoteKind.Gold, "dex");
      var snap = new HudSnapshotBuilder().Build(gs, default, feed, null);
      Assert.That(snap.Notes.Count, Is.EqualTo(2));
      Assert.That(snap.Notes[0].From, Is.EqualTo("dex"));
      Assert.That(snap.Notes[1].Kind, Is.EqualTo(NoteKind.Alert));
    }

    [Test]
    public void RouterBuildsTheGateInputFromLiveUi()
    {
      var gs = GameState.NewGame(1, null);
      var ui = new UiRouter();
      Assert.That(SaveGate.Check(ui.BuildGateInput(gs)).Ok, Is.True);
      ui.TalkStarted();
      Assert.That(SaveGate.Check(ui.BuildGateInput(gs)).ReasonId, Is.EqualTo(UiIds.SaveBlockedTalk));
      ui.TalkEnded();
      OpenSale(ui, StreetType.Caller);
      Assert.That(SaveGate.Check(ui.BuildGateInput(gs)).ReasonId, Is.EqualTo(UiIds.SaveBlockedSale));
      ui.Sale.Select(); ui.Sale.Select(); ui.Sale.WalkAway();
      Assert.That(ui.InSale, Is.False);
      Assert.That(SaveGate.Check(ui.BuildGateInput(gs)).ReasonId, Is.EqualTo(UiIds.SaveBlockedCaller), "caller still dialling");
      Assert.That(SaveGate.Check(ui.BuildGateInput(gs, grounded: false)).Ok, Is.False);
    }

    [Test]
    public void ResetDropsADiallingCallerSoSavingWorks()
    {
      var gs = GameState.NewGame(1, null);
      var ui = new UiRouter();
      OpenSale(ui, StreetType.Caller);
      ui.Sale.Select(); ui.Sale.Select(); ui.Sale.WalkAway();
      Assert.That(ui.CallerDialing, Is.True);
      Assert.That(SaveGate.Check(ui.BuildGateInput(gs)).Ok, Is.False);
      ui.Gate.RequestAutosave("sleep");
      ui.Reset(false);
      Assert.That(ui.Sale.Deal, Is.Null);
      Assert.That(ui.CallerDialing, Is.False);
      Assert.That(ui.InSale, Is.False);
      Assert.That(ui.Gate.PendingAutosave, Is.Null);
      Assert.That(SaveGate.Check(ui.BuildGateInput(gs)).Ok, Is.True, "a new game or load can save again");
    }

    [Test]
    public void CopEyesFollowTheM1BrainIcon()
    {
      var police = new PoliceState();
      EyeState Eye(BrainState b, bool sees = false, float aw = 0f) =>
        HudSnapshotBuilder.EyeFor(new CopRecord { Brain = b, Mode = CopMode.Patrol, Sees = sees, Awareness = aw }, police);
      Assert.That(Eye(BrainState.Patrol), Is.EqualTo(EyeState.None));
      Assert.That(Eye(BrainState.Patrol, sees: true), Is.EqualTo(EyeState.Sees));
      Assert.That(Eye(BrainState.Patrol, sees: true, aw: 10f), Is.EqualTo(EyeState.Noticing));
      Assert.That(Eye(BrainState.Notice), Is.EqualTo(EyeState.Noticing));
      Assert.That(Eye(BrainState.Stop), Is.EqualTo(EyeState.WantsStop));
      Assert.That(Eye(BrainState.Frisk), Is.EqualTo(EyeState.WantsStop));
      Assert.That(Eye(BrainState.Chase), Is.EqualTo(EyeState.Chasing));
      Assert.That(Eye(BrainState.Engage), Is.EqualTo(EyeState.Chasing));
      Assert.That(Eye(BrainState.SearchLkp), Is.EqualTo(EyeState.Lost));
      Assert.That(Eye(BrainState.Investigate), Is.EqualTo(EyeState.Lost));
      // Each eye matches the icon the brain puts on the cop's intent.
      foreach (BrainState b in System.Enum.GetValues(typeof(BrainState)))
      {
        var c = new CopRecord { Brain = b, Mode = CopMode.Patrol };
        Assert.That(HudSnapshotBuilder.EyeFor(c, police), Is.EqualTo(HudSnapshotBuilder.EyeFor(CopBrain.Icon(c), false)), b.ToString());
      }
      // Down cops show nothing whatever the brain says.
      Assert.That(HudSnapshotBuilder.EyeFor(new CopRecord { Brain = BrainState.Chase, Mode = CopMode.Down }, police), Is.EqualTo(EyeState.None));
    }

    [Test]
    public void SnapshotsAreDoubleBuffered()
    {
      var gs = GameState.NewGame(1, null);
      var b = new HudSnapshotBuilder();
      gs.Players[0].Wallet.Dirty = 10;
      var first = b.Build(gs, default, null, null);
      gs.Players[0].Wallet.Dirty = 20;
      var second = b.Build(gs, default, null, null);
      Assert.That(first, Is.Not.SameAs(second));
      Assert.That(first.Dirty, Is.EqualTo(10), "last frame's snapshot is untouched by this frame's build");
      Assert.That(second.Frame, Is.GreaterThan(first.Frame));
    }
  }
}
