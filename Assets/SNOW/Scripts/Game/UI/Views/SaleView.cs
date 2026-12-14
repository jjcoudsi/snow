// M1-17: the street sale panel as UI Toolkit over the M1-16 SaleModel (GAME_PLAN 8.1): product line
// (contraband pink), the ask, patience pips, his counter, the action row for the panel state, and the
// outcome (sold / walked with the reason). Rebuilds text only when the deal changed.
using UnityEngine;
using UnityEngine.UIElements;

namespace Snow.Game
{
  using Snow.Sim.Customers;
  using Snow.Sim.Text;
  using Snow.Sim.UI;
  using static ViewKit;

  public sealed class SaleView
  {
    const int MaxPips = 6;
    const string KeyBack = "[Q]", KeyInteract = "[E]";

    /// <summary>The caller talk-down price. SaleModel keeps its deal's tuning private, so this starts at the
    /// tuning default; the game sets the loaded value (see report: SaleModel.TalkDownCost would remove this).</summary>
    public long TalkDownCost = new StreetTuning().CallerTalkDownCost;

    public readonly VisualElement Root;
    readonly LocArgs _args = new LocArgs(8);
    readonly VisualElement _panel, _pipsRow, _actions;
    readonly Label _title, _product, _ask, _counter, _patience, _outcome, _main, _alt, _walk;
    readonly VisualElement[] _pips = new VisualElement[MaxPips];
    int _key = int.MinValue;

    public SaleView()
    {
      Root = El(null, "sale-wrap");
      _panel = El(Root, "sale");
      _title = Txt(_panel, "sale-title");
      _product = Txt(_panel, "sale-product");
      _ask = Txt(_panel, "sale-ask");
      _counter = Txt(_panel, "sale-counter");
      var pr = El(_panel, null, "sale-row");
      _patience = Txt(pr, "sale-patience-label");
      _pipsRow = El(pr, null, "pips");
      for (int i = 0; i < MaxPips; i++) _pips[i] = El(_pipsRow, null, "pip");
      _actions = El(_panel, "sale-actions");
      _main = Txt(_actions, null, "txt sale-action sale-action--main");  // loc-ok: USS class names
      _alt = Txt(_actions, null, "txt sale-action");  // loc-ok: USS class names
      _walk = Txt(_actions, null, "txt sale-action");  // loc-ok: USS class names
      _outcome = Txt(_panel, "sale-outcome");
      Root.style.display = DisplayStyle.None;
    }

    public void Invalidate() => _key = int.MinValue;

    public void Tick(SaleModel m)
    {
      bool open = m != null && m.IsOpen && m.Deal != null;
      Show(Root, open);
      if (!open) return;
      var d = m.Deal;
      int key;
      unchecked
      {
        key = (int)m.Panel * 7 + (int)d.Phase * 131 + (int)m.Ask * 31 + (int)d.Counter * 17 + d.Rounds * 1031 + m.ProductIndex * 7919
            + m.Patience * 104729 + (int)d.DialLeft * 613 + (d.Settled ? 1 : 0) + (int)d.Walk * 4271 + (int)d.Price * 3;
        key = key * 31 + (d.ProductId != null ? d.ProductId.GetHashCode() : 0);
      }
      if (key == _key) return;
      _key = key;
      Rebuild(m, d);
    }

    void Rebuild(SaleModel m, StreetDealState d)
    {
      _title.text = Loc.Get("ui.sale.title");
      string prodKey = "product." + d.ProductId;
      _product.text = Loc.Format("ui.sale.product", _args.Clear().Set("product", Loc.Has(prodKey) ? Loc.Get(prodKey) : d.ProductId ?? "").Set("mix", d.Mix));
      _ask.text = Loc.Format("ui.sale.ask", _args.Clear().Set("amount", m.Ask));

      bool countered = m.Panel == SalePanel.Countered;
      Show(_counter, countered);
      if (countered) _counter.text = Loc.Format("ui.sale.counter", _args.Clear().Set("amount", d.Counter));

      bool outcome = m.Panel == SalePanel.Outcome;
      _patience.text = Loc.Get("ui.sale.patience");
      Show(_patience.parent, !outcome);
      int total = Mathf.Min(MaxPips, m.Patience + d.Rounds); // remaining + spent = the buyer's patience rounds
      for (int i = 0; i < MaxPips; i++) { Show(_pips[i], i < total); Class(_pips[i], "pip--on", i < m.Patience); }

      Show(_actions, !outcome);
      Show(_outcome, outcome);
      Class(_panel, "sale--sold", outcome && d.Phase == StreetDealPhase.Sold);
      Class(_panel, "sale--walked", outcome && d.Phase == StreetDealPhase.Walked);
      if (outcome)
      {
        string reason = m.ClosedReasonId;
        _outcome.text = d.Phase == StreetDealPhase.Sold
          ? Loc.Format("hud.cash", _args.Clear().Set("amount", d.Price))   // requested: ui.sale.sold
          : reason != null ? Loc.Get(reason) : "";                          // requested: ui.sale.walked
        return;
      }

      _walk.text = Loc.Format("ui.sale.walk", _args.Clear().Set("back", KeyBack));
      switch (m.Panel)
      {
        case SalePanel.Reading:
          _main.text = Loc.Get("ui.sale.offer");
          Show(_alt, false);
          break;
        case SalePanel.Offering:
          _main.text = Loc.Get("ui.sale.offer");
          Show(_alt, false); // A/D step label needs the deal's step (requested: ui.sale.step + SaleModel.AskStep)
          break;
        case SalePanel.Countered:
          _main.text = m.Ask == d.Counter ? Loc.Format("ui.sale.take", _args.Clear().Set("amount", d.Counter)) : Loc.Get("ui.sale.offer");
          Show(_alt, false);
          break;
        case SalePanel.Dialing:
          _main.text = Loc.Format("ui.sale.talkDown", _args.Clear().Set("interact", KeyInteract).Set("amount", TalkDownCost));
          Show(_alt, false);
          break;
      }
    }
  }
}
