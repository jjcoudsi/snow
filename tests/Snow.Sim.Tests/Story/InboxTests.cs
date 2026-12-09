// Inbox (phone texts): kept from the deleted W2-08 LegacyRun suite; the inbox is shared by M1.
using NUnit.Framework;
using Snow.Sim.Story;

namespace Snow.Sim.Tests.Story
{
  public class InboxTests
  {
    [Test]
    public void InboxKeepsTwentyNewestFirst()
    {
      var st = new StoryState();
      var inbox = new Inbox(st, 20);
      var q = new EventQueue();
      for (int i = 0; i < 25; i++) inbox.Send("tess", "t" + i, null, q);
      Assert.That(inbox.Count, Is.EqualTo(20));
      Assert.That(inbox[0].TextId, Is.EqualTo("t24"));
      Assert.That(inbox[19].TextId, Is.EqualTo("t5"));
      Assert.That(inbox.Unread, Is.EqualTo(25));
      Assert.That(q.Count, Is.EqualTo(25));
      inbox.MarkRead();
      Assert.That(inbox.Unread, Is.EqualTo(0));
    }
  }
}
