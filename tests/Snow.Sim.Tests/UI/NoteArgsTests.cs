// Playtest 2026-12-15: Dex's front note logged "'note.dex.front' needs a number for {count}" and "is missing arg
// {amount}": the Note event carried only the amount and the HUD rendered the bare id. The event now carries both
// (Value = owed, Count = packs) and NoteArgs fills every note's {args} from its event, for HudPresenter's IMGUI note
// and HudView's toast (the NoteFeed keeps the event).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Story;
using Snow.Sim.Tests.Story;
using Snow.Sim.Tests.Text;
using Snow.Sim.Text;
using Snow.Sim.UI;

namespace Snow.Sim.Tests.UI
{
  public class NoteArgsTests
  {
    static LocTable En(List<string> log)
    {
      var t = LocTable.Parse(LocTestPaths.ReadEnJson());
      t.Log = log.Add;
      t.KeyNameProvider = action => "K";
      return t;
    }

    [Test]
    public void DexFrontNoteFormatsWithPacksAndAmountAgainstEnJson()
    {
      var log = new List<string>();
      var t = En(log);
      var g = DexRig.Make();
      var e = g.Drain().First(x => x.Kind == SimEventKind.Note && x.Text == "note.dex.front");
      Assert.That(e.Value, Is.EqualTo(150), "amount owed");
      Assert.That(e.Count, Is.EqualTo(4), "packs fronted");
      string body = t.Format(e.Text, NoteArgs.Fill(e, new LocArgs()));
      Assert.That(log, Is.Empty, string.Join("\n", log));
      Assert.That(body, Does.Not.Contain("{"));
      Assert.That(body, Does.Contain("4 packs"));
      Assert.That(body, Does.Contain("150"));
    }

    [Test]
    public void EveryNoteWithArgsFormatsWithoutMissingArgs()
    {
      var log = new List<string>();
      var t = En(log);
      var args = new LocArgs();
      var notes = new[]
      {
        new SimEvent(SimEventKind.Note, 0, "dex", "note.dex.front", value: 150, count: 4),
        new SimEvent(SimEventKind.Note, 0, text: "note.busted.search", value: 40, count: 2),
        new SimEvent(SimEventKind.Note, 0, text: "note.robbed", value: 1),
        new SimEvent(SimEventKind.Note, 0, text: "note.packed", cue: "street_cut", value: 3),
        new SimEvent(SimEventKind.Note, 0, text: "note.sale", cue: "street_cut", value: 25),
        new SimEvent(SimEventKind.Note, 0, text: "note.sale.dexCut", cue: "street_cut", value: 20, count: 5),
        new SimEvent(SimEventKind.Note, 0, "hint", "hint.sleep", value: 20 * 60, count: 4 * 60),
        new SimEvent(SimEventKind.Note, 0, "hint", "hint.orderWindow", value: 9 * 60),
        new SimEvent(SimEventKind.Note, -1, "skater_jo", "note.snitch", "cue", 2500),
        new SimEvent(SimEventKind.Note, 0, "skater_jo", "note.regular.new"),
        new SimEvent(SimEventKind.Note, 0, "brenda", "note.contacts.added", cue: "walt"),
      };
      foreach (var e in notes)
      {
        Assert.That(t.Has(e.Text), Is.True, e.Text);
        string body = t.Format(e.Text, NoteArgs.Fill(e, args));
        Assert.That(body, Does.Not.Contain("{"), e.Text + ": " + body);
      }
      Assert.That(log, Is.Empty, string.Join("\n", log));
    }

    [Test]
    public void FeedKeepsTheEventAndMergesOnlyEqualArgs()
    {
      var feed = new NoteFeed();
      var a = new SimEvent(SimEventKind.Note, 0, null, "note.robbed", value: 1);
      var b = new SimEvent(SimEventKind.Note, 0, null, "note.robbed", value: 2);
      feed.Push(a);
      feed.Push(a);
      Assert.That(feed.Notes.Count, Is.EqualTo(1));
      Assert.That(feed.Notes[0].Count, Is.EqualTo(2));
      Assert.That(feed.Notes[0].HasSrc, Is.True);
      Assert.That(feed.Notes[0].Src.Value, Is.EqualTo(1));
      feed.Push(b);
      Assert.That(feed.Notes.Count, Is.EqualTo(2), "different args, different toast");
      Assert.That(feed.Notes[0].Src.Value, Is.EqualTo(2));
      feed.Push("note.robbed");
      Assert.That(feed.Notes.Count, Is.EqualTo(3), "an id-only note never merges into an event note");
      Assert.That(feed.Notes[0].HasSrc, Is.False);
    }
  }
}
