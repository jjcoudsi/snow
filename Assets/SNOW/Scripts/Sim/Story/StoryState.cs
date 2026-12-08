// Snow.Sim story (W2-08): saveable story state. Plain data, ids only. GameState gets one field for it
// (owned by GameState's owner): public Snow.Sim.Story.StoryState Story = new Snow.Sim.Story.StoryState();
using System;
using System.Collections.Generic;

namespace Snow.Sim.Story
{
  /// <summary>Where the run is. Summary = end-of-day screen; Over / Won end the run.</summary>
  public enum RunPhase { Playing, Summary, Over, Won }

  /// <summary>Why the run ended (Over / Won).</summary>
  public enum RunEnd { None, DebtShort, BustedSearch, BustedRaid, DebtCleared }

  /// <summary>What a strike came from (today: a stop-and-search find, or a raid that found product).</summary>
  public enum StrikeCause { Search, Raid }

  [Serializable]
  public sealed class StoryState
  {
    public RunPhase Phase;
    public RunEnd End;
    /// <summary>DebtShort: dollars short. DebtCleared: the score.</summary>
    public long EndAmount;

    public int Strikes;
    public long DebtPaid;

    /// <summary>Today's numbers (reset each morning).</summary>
    public DayStats Stats = new DayStats();
    /// <summary>Copy of Stats taken when the day ended, with the day and the payment taken.</summary>
    public DayStats SummaryStats = new DayStats();
    public int SummaryDay;
    public long SummaryDue;

    /// <summary>Phone texts, newest first.</summary>
    public List<InboxMessage> Inbox = new List<InboxMessage>();
    public int Unread;
    public int NextMessageId = 1;

    /// <summary>The job the compass follows (Order jobs also need ActiveOrderId).</summary>
    public JobKind ActiveJob;
    public int ActiveOrderId;
  }

  [Serializable]
  public sealed class DayStats
  {
    public int Sold, Seized, Dealer;
    public long Earned, Laundered, Spent;

    public void Reset() { Sold = Seized = Dealer = 0; Earned = Laundered = Spent = 0; }

    public void CopyFrom(DayStats o)
    {
      Sold = o.Sold; Seized = o.Seized; Dealer = o.Dealer;
      Earned = o.Earned; Laundered = o.Laundered; Spent = o.Spent;
    }
  }

  /// <summary>One phone text: a string id plus its args, from a sender id (name.* key suffix or customer id).</summary>
  [Serializable]
  public sealed class InboxMessage
  {
    public int Id;
    public string From;
    public string TextId;
    public int Day;
    public int Minute;
    public List<TextArg> Args = new List<TextArg>();

    public InboxMessage With(string name, long value)
    {
      Args.Add(new TextArg { Name = name, Num = value });
      return this;
    }

    public InboxMessage With(string name, string value)
    {
      Args.Add(new TextArg { Name = name, Str = value ?? "", IsText = true });
      return this;
    }

    public bool TryGet(string name, out long value)
    {
      foreach (var a in Args) if (!a.IsText && string.Equals(a.Name, name, StringComparison.Ordinal)) { value = a.Num; return true; }
      value = 0;
      return false;
    }

    public bool TryGet(string name, out string value)
    {
      foreach (var a in Args) if (a.IsText && string.Equals(a.Name, name, StringComparison.Ordinal)) { value = a.Str; return true; }
      value = null;
      return false;
    }
  }

  [Serializable]
  public struct TextArg
  {
    public string Name;
    public bool IsText;
    public long Num;
    public string Str;
  }
}
