// Snow.Sim story: display names for sender ids (texts, captions, notes). Story code and SimEvents carry a
// bare sender id ("vince", "dex", a regular's id); strings/en.json keeps the names under name.<id> (story
// characters) or customer.<id> (regulars). One resolver so the phone, the toasts and the captions agree.
using Snow.Sim.Text;

namespace Snow.Sim.Story
{
  public static class Senders
  {
    /// <summary>The string id of a sender's name: name.&lt;id&gt; (the raid dealer is Dex), else customer.&lt;id&gt;,
    /// else null when en.json has neither.</summary>
    public static string NameId(string from) => NameId(from, Loc.Table);

    /// <summary><see cref="NameId(string)"/> against a given table (tests).</summary>
    public static string NameId(string from, LocTable table)
    {
      if (string.IsNullOrEmpty(from) || table == null) return null;
      if (from == RaidText.FromDealer) return "name.dex";
      string k = "name." + from;
      if (table.Has(k)) return k;
      k = "customer." + from;
      return table.Has(k) ? k : null;
    }

    /// <summary>A sender's display name; the bare id when en.json has no name for it (never a "missing id" warning).</summary>
    public static string Name(string from)
    {
      string id = NameId(from);
      return id != null ? Loc.Get(id) : from ?? "";
    }
  }
}
