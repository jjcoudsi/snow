// Playtest bug: with the UI Toolkit views on (router mode) nothing ticked the phone's read dwell, so texts were
// never marked read and the unread badge stuck after opening Dex's thread. UiRouter.Tick is the per-frame hook
// (HudPresenter.TickPhone calls it); these pin that it marks read, only marks read, and allocates nothing.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Story;
using Snow.Sim.UI;

namespace Snow.Sim.Tests.UI
{
  public class PhoneReadTests
  {
    static readonly SaveGateResult Calm = SaveGateResult.Calm;
    const float Frame = 1f / 60f;

    static StoryState StoryWith(params string[] from)
    {
      var s = new StoryState();
      var inbox = new Inbox(s);
      var clock = GameClock.StartAt(1, 8 * 60);
      foreach (var f in from) inbox.Add(f, "dex.open.01", clock);
      return s;
    }

    static void Frames(UiRouter ui, List<InboxMessage> inbox, int n)
    {
      for (int i = 0; i < n; i++) { ui.BeginFrame(); ui.Sync(); ui.Handle(UiCommand.None, inbox, 0, 0, Calm); ui.Tick(Frame, inbox); }
    }

    [Test]
    public void RouterTickMarksDexThreadReadAndClearsTheBadge()
    {
      var gs = GameState.NewGame(1, null);
      var inbox = new Inbox(gs.Story);
      inbox.Add("dex", "dex.open.01", gs.Clock);
      inbox.Add("dex", "dex.open.01", gs.Clock);
      var ui = new UiRouter();
      var b = new HudSnapshotBuilder();
      Assert.That(b.Build(gs, default, null, ui.Reads).Unread, Is.EqualTo(2));

      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, gs.Story.Inbox, 0, 0, Calm);
      Assert.That(ui.Phone.Thread, Is.EqualTo("dex"), "Tab opens on Dex's unread thread");
      Frames(ui, gs.Story.Inbox, 10);
      Assert.That(ui.Reads.Unread(gs.Story.Inbox), Is.EqualTo(2), "not read before the 0.5 s dwell");
      Frames(ui, gs.Story.Inbox, 30);
      Assert.That(ui.Tick(Frame, gs.Story.Inbox), Is.EqualTo(0));
      Assert.That(b.Build(gs, default, null, ui.Reads).Unread, Is.EqualTo(0), "badge clears");
      Assert.That(ui.Phone.IsOpen, Is.True);
    }

    [Test]
    public void ThreadPickedFromTheListIsReadAfterTheDwell()
    {
      var story = StoryWith("dex", "jo");  // jo newest
      var ui = new UiRouter();
      ui.Reads.MarkRead(story.Inbox[0].Id);  // jo already read: Tab opens on dex
      ui.BeginFrame();
      ui.Handle(UiCommand.Phone, story.Inbox, 0, 0, Calm);
      ui.BeginFrame();
      ui.Handle(UiCommand.Back, story.Inbox, 0, 0, Calm);  // to the thread list
      Assert.That(ui.Phone.Thread, Is.Null);
      Frames(ui, story.Inbox, 60);
      Assert.That(ui.Reads.Unread(story.Inbox), Is.EqualTo(1), "the thread list reads nothing");

      ui.BeginFrame();
      ui.Handle(UiCommand.Down, story.Inbox, 0, 0, Calm);  // dex is second
      ui.BeginFrame();
      ui.Handle(UiCommand.Select, story.Inbox, 0, 0, Calm);
      Assert.That(ui.Phone.Thread, Is.EqualTo("dex"));
      Frames(ui, story.Inbox, 31);
      Assert.That(ui.Reads.Unread(story.Inbox), Is.EqualTo(0));
    }

    [Test]
    public void ClosedOrHomePhoneReadsNothing()
    {
      var story = StoryWith("dex");
      var ui = new UiRouter();
      Frames(ui, story.Inbox, 60);
      Assert.That(ui.Reads.Unread(story.Inbox), Is.EqualTo(1), "closed phone");

      ui.BeginFrame(); ui.Handle(UiCommand.Phone, story.Inbox, 0, 0, Calm);
      ui.BeginFrame(); ui.Handle(UiCommand.Back, story.Inbox, 0, 0, Calm);  // thread -> list
      ui.BeginFrame(); ui.Handle(UiCommand.Back, story.Inbox, 0, 0, Calm);  // list -> home
      Assert.That(ui.Phone.Screen, Is.EqualTo(PhoneScreen.Home));
      Frames(ui, story.Inbox, 60);
      Assert.That(ui.Reads.Unread(story.Inbox), Is.EqualTo(1), "home screen");
    }

    // James's bug suspect: marking read must never close the phone, move it, or touch the story.
    [Test]
    public void MarkingReadNeverClosesThePhoneOrChangesTheStory()
    {
      var gs = GameState.NewGame(1, null);
      new Inbox(gs.Story).Add("dex", "dex.open.01", gs.Clock);
      var ui = new UiRouter();
      var reasons = new List<string>();
      ui.PhoneClosed = reasons.Add;
      ui.BeginFrame(); ui.Handle(UiCommand.Phone, gs.Story.Inbox, 0, 0, Calm);
      int msgs = gs.Story.Inbox.Count, nextId = gs.Story.NextMessageId, unreadCounter = gs.Story.Unread;
      var screen = ui.Phone.Screen; var thread = ui.Phone.Thread;

      Frames(ui, gs.Story.Inbox, 300);

      Assert.That(ui.Reads.Unread(gs.Story.Inbox), Is.EqualTo(0));
      Assert.That(ui.Phone.IsOpen, Is.True);
      Assert.That(ui.Phone.Screen, Is.EqualTo(screen));
      Assert.That(ui.Phone.Thread, Is.EqualTo(thread));
      Assert.That(ui.Focus.Top, Is.EqualTo(UiLayer.Phone));
      Assert.That(reasons, Is.Empty);
      Assert.That(ui.LastPhoneCloseReason, Is.Null);
      Assert.That(gs.Story.Inbox.Count, Is.EqualTo(msgs));
      Assert.That(gs.Story.NextMessageId, Is.EqualTo(nextId));
      Assert.That(gs.Story.Unread, Is.EqualTo(unreadCounter), "the router never writes story state");
    }

    [Test]
    public void InboxMarkReadOnlyZeroesTheLegacyCounter()
    {
      var story = StoryWith("dex", "dex");
      var inbox = new Inbox(story);
      Assert.That(inbox.Unread, Is.EqualTo(2));
      inbox.MarkRead();
      Assert.That(inbox.Unread, Is.EqualTo(0));
      Assert.That(story.Inbox.Count, Is.EqualTo(2), "no message is touched");
    }

    [Test]
    public void RouterTickAllocatesNothingPerFrame()
    {
      var story = StoryWith("dex", "jo", "dex", "brenda");
      var open = new UiRouter();
      open.BeginFrame(); open.Handle(UiCommand.Phone, story.Inbox, 0, 0, Calm);
      var closed = new UiRouter();
      // warm up both paths (JIT tiering, marks list grown, dwell passed)
      for (int i = 0; i < 2000; i++) { open.Tick(Frame, story.Inbox); closed.Tick(Frame, story.Inbox); }
      Assert.That(open.Reads.Unread(story.Inbox), Is.LessThan(4), "the open thread was read");

      long before = GC.GetAllocatedBytesForCurrentThread();
      for (int i = 0; i < 1000; i++) { open.Tick(Frame, story.Inbox); closed.Tick(Frame, story.Inbox); }
      long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
      // Per-frame garbage would be >= 1000 x 24 bytes; allow a one-off runtime blip, never a per-frame cost.
      Assert.That(bytes, Is.LessThan(1000), "UiRouter.Tick allocates per frame");
    }
  }
}
