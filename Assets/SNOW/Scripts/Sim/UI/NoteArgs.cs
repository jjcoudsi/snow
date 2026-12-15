// Snow.Sim UI: the {args} of a HUD note, from the Note SimEvent that raised it. A text message keeps its args on the
// InboxMessage (Inbox.FillArgs); a note has only its event, so each note id with placeholders in strings/en.json
// says here which event field feeds which arg. HudPresenter (IMGUI) and HudView (UI Toolkit toast) both format
// through this, so the two agree. Notes without placeholders fill nothing.
using Snow.Sim.Story;
using Snow.Sim.Text;

namespace Snow.Sim.UI
{
  public static class NoteArgs
  {
    /// <summary>Clears <paramref name="into"/> and fills the args note <paramref name="e"/>'s text id needs (no
    /// allocation for number args; names resolve through Senders / product.*). Returns <paramref name="into"/>.</summary>
    public static LocArgs Fill(in SimEvent e, LocArgs into)
    {
      into.Clear();
      switch (e.Text)
      {
        case "note.dex.front":      // Dex.GiveFront: Value = owed, Count = packs fronted
        case "note.busted.search":  // Caught: Value = dirty cash lost, Count = packs seized
          into.Set("count", e.Count).Set("amount", e.Value); break;
        case "note.robbed": into.Set("count", e.Value); break;                                // Value = packs taken
        case "note.packed": into.Set("product", Product(e.Cue)).Set("mix", e.Value); break;   // Cue = product id
        case "note.sale": into.Set("amount", e.Value).Set("product", Product(e.Cue)); break;  // Value = net, Cue = product
        case "note.sale.dexCut": into.Set("amount", e.Value).Set("cut", e.Count); break;  // Count = Dex's share
        case "hint.sleep": into.Set("from", e.Value).Set("to", e.Count); break;               // minutes of day
        case "hint.orderWindow": into.Set("time", e.Value); break;
        case "note.snitch": case "note.regular.new": into.Set("name", Senders.Name(e.From)); break;
        case "note.contacts.added": into.Set("name", Senders.Name(e.From)).Set("name2", Senders.Name(e.Cue)); break;
      }
      return into;
    }

    /// <summary>A product id's display name (product.&lt;id&gt;), else the id.</summary>
    public static string Product(string id)
    {
      if (string.IsNullOrEmpty(id)) return "";
      string k = "product." + id;
      return Loc.Has(k) ? Loc.Get(k) : id;
    }
  }
}
