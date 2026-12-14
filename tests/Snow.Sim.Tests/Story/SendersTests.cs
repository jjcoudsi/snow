// Playtest 2026-12-14: captions logged "Loc: missing id 'vince'" (a bare sender id formatted as a string id) and
// the text toast logged "'vince.open.01' is missing arg {amount}" (the toast rendered the text id without the
// message's args). Senders resolves sender ids; Inbox.Newest finds the message (and its args) behind a toast.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Story;
using Snow.Sim.Tests.Text;
using Snow.Sim.Text;

namespace Snow.Sim.Tests.Story
{
  public class SendersTests
  {
    static LocTable En(List<string> log)
    {
      var t = LocTable.Parse(LocTestPaths.ReadEnJson());
      t.Log = log.Add;
      t.KeyNameProvider = action => "K";
      return t;
    }

    [TestCase("vince", "name.vince")]
    [TestCase("dex", "name.dex")]
    [TestCase("tess", "name.tess")]
    [TestCase(RaidText.FromPike, "name.pike")]
    [TestCase(RaidText.FromScanner, "name.scanner")]
    [TestCase(RaidText.FromDealer, "name.dex")]
    [TestCase("skater_jo", "customer.skater_jo")]
    public void StoryAndRaidSendersResolveToTheirNameIds(string from, string nameId)
    {
      var t = En(new List<string>());
      Assert.That(Senders.NameId(from, t), Is.EqualTo(nameId));
      Assert.That(t.Has(nameId), Is.True);
    }

    [Test]
    public void UnknownOrEmptySendersHaveNoNameId()
    {
      var t = En(new List<string>());
      Assert.That(Senders.NameId("nobody_at_all", t), Is.Null);
      Assert.That(Senders.NameId(null, t), Is.Null);
      Assert.That(Senders.NameId("", t), Is.Null);
    }

    [Test]
    public void EveryOpeningAndStageTextHasANamedSenderAndAllItsArgs()
    {
      var log = new List<string>();
      var t = En(log);
      var s = new OpeningScript();
      s.RunStage();
      Assert.That(s.Story.Inbox, Is.Not.Empty);
      var args = new LocArgs();
      foreach (var m in s.Story.Inbox)
      {
        Assert.That(Senders.NameId(m.From, t), Is.Not.Null, "no name.* / customer.* id for sender '" + m.From + "' (" + m.TextId + ")");
        t.Format(m.TextId, Inbox.FillArgs(m, args));
      }
      Assert.That(log, Is.Empty, string.Join("\n", log));
    }

    [Test]
    public void TheToastForVincesOpeningTextFindsTheDebtAmount()
    {
      var log = new List<string>();
      var t = En(log);
      var s = new OpeningScript();
      s.Opening.Start(s.Clock, s.Events);
      s.Play(11);
      var e = s.Log.First(x => x.Kind == SimEventKind.Text && x.Text == "vince.open.01");
      var m = Inbox.Newest(s.Story.Inbox, e.From, e.Text);
      Assert.That(m, Is.Not.Null);
      string body = t.Format(m.TextId, Inbox.FillArgs(m, new LocArgs()));
      Assert.That(log, Is.Empty, string.Join("\n", log));
      Assert.That(body, Does.Not.Contain("{"));
    }

    [Test]
    public void NewestPicksTheLatestMatchFromThatSenderOnly()
    {
      var story = new StoryState();
      var inbox = new Inbox(story);
      var older = inbox.Add("dex", "dex.open.01", null).With("amount", 1);
      inbox.Add("tess", "dex.open.01", null);
      var newer = inbox.Add("dex", "dex.open.01", null).With("amount", 2);
      Assert.That(Inbox.Newest(story.Inbox, "dex", "dex.open.01"), Is.SameAs(newer));
      Assert.That(Inbox.Newest(story.Inbox, "dex", "dex.open.01"), Is.Not.SameAs(older));
      Assert.That(Inbox.Newest(story.Inbox, "vince", "dex.open.01"), Is.Null);
      Assert.That(Inbox.Newest(null, "dex", "dex.open.01"), Is.Null);
    }
  }
}
