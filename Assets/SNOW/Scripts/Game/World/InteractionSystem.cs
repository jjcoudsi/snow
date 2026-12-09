// PROTOTYPE - NOT FOR PRODUCTION
// W2-09: what you are looking at and what E / F / Z / X do there (from SnowGame.cs Interact/Prompt and
// the packing block of SnowGame.Play.cs). Every rule is a Sim command (Stash, Supply, Wallet, Dealer,
// LegacyRun.Deliver, PackingStation); this class picks the target, shows the prompt and the notes.
using System.Collections.Generic;
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Combat;
  using Snow.Sim.Text;

  public sealed class InteractionSystem
  {
    GameContext _x;
    readonly Dictionary<string, Spot> _dropSpots = new Dictionary<string, Spot>();

    /// <summary>The spot under the crosshair this frame (null = none). Drops carry their order id.</summary>
    public Spot Target;
    public int TargetOrderId;
    /// <summary>F held at an owned bench this frame.</summary>
    public bool Packing;
    string _packStashId;
    readonly LocArgs _args = new LocArgs(4);

    public void Init(GameContext ctx) { _x = ctx; _m1.Init(ctx); }

    readonly M1Interactions _m1 = new M1Interactions();  // M1 mode: Dex, bed, Pike, laundering (qa N1)

    public void ResetRun() { _dropSpots.Clear(); Target = null; Packing = false; if (_x.Talk != null) _x.Talk.Cancel(); }

    SimHost Sim => _x.Sim;
    SnowConfig C => _x.C;

    // ---- targeting ------------------------------------------------------------------------------

    /// <summary>Picks the target and the packing state for this frame (before movement).</summary>
    public void UpdateTarget()
    {
      Target = LookTarget(out TargetOrderId);
      Packing = SnowInput.Held(K.F) && Target != null && Target.kind == "stash" && Sim.Stash(Target.id).State.Owned;
      _packStashId = Packing ? Target.id : null;
    }

    Spot LookTarget(out int orderId)
    {
      orderId = 0;
      Vector3 fwd = _x.Look.Forward, pos = _x.Motor.Pos;
      Spot best = null; float bestScore = 1e9f;
      foreach (var s in _x.View.Spots) Score(s, pos, fwd, ref best, ref bestScore);
      if (Sim.IsM1 && _x.Street.CanDeal) { var peds = _x.Street.Spots; for (int i = 0; i < peds.Count; i++) Score(peds[i], pos, fwd, ref best, ref bestScore); }
      if (Sim.IsM1) { var loot = _x.Street.Loot; for (int i = 0; i < loot.Count; i++) Score(loot[i], pos, fwd, ref best, ref bestScore); }
      var open = Sim.Orders.Open;  // index loop: no boxed enumerator (review F2)
      for (int i = 0; i < open.Count; i++)
      {
        var o = open[i];
        var d = DropSpot(o.DropId); if (d == null) continue;
        Spot before = best;
        Score(d, pos, fwd, ref best, ref bestScore);
        if (best != before) orderId = o.Id;
      }
      if (best != null && best.kind != "drop") orderId = 0;
      return best;
    }

    void Score(Spot s, Vector3 pos, Vector3 fwd, ref Spot best, ref float bestScore)
    {
      Vector3 d = s.pos - pos; d.y = 0; float dist = d.magnitude;
      if (dist > C.reach + 0.8f) return;
      float dot = Vector3.Dot(d / Mathf.Max(dist, 0.001f), fwd);
      if (dot < 0.6f && dist > 1.2f) return;
      float sc = dist * (2 - dot);
      if (sc < bestScore) { bestScore = sc; best = s; }
    }

    Spot DropSpot(string dropId)
    {
      Spot s;
      if (_dropSpots.TryGetValue(dropId, out s)) return s;
      var d = _x.View.DropById(dropId); if (d == null) return null;
      s = new Spot { id = d.id, kind = "drop", name = d.name, pos = d.pos };
      _dropSpots[dropId] = s;
      return s;
    }

    public static string CustomerName(string id) { string k = "customer." + id; return Loc.Has(k) ? Loc.Get(k) : id; }
    // Legacy key glyphs for {..:key} placeholders (M1 input glyphs replace these with the HUD rework).
    const string KeyE = "[E]", KeyF = "[F]", KeyZ = "Z", KeyX = "X";

    string Say(string speakerId, string lineId) => Loc.Get(speakerId) + ": \u201C" + Loc.Get(lineId) + "\u201D";

    // ---- prompt ---------------------------------------------------------------------------------

    Spot _promptSpot;
    int _promptKey;
    string _prompt;

    /// <summary>The prompt for the current target. Cached: rebuilt only when the target or a value it shows changes
    /// (no per-frame string building).</summary>
    public string Prompt()
    {
      var s = Target;
      if (s == null) return null;
      int key = PromptKey(s);
      if (s == _promptSpot && key == _promptKey) return _prompt;
      _promptSpot = s; _promptKey = key;
      _prompt = BuildPrompt(s);
      return _prompt;
    }

    static int Mix(int h, long v) => unchecked(h * 31 + (int)v ^ (int)(v >> 32));

    /// <summary>A hash of every value the prompt text for s depends on (no allocation).</summary>
    int PromptKey(Spot s)
    {
      if (Sim.IsM1 && M1Interactions.Owns(s.kind)) return _m1.PromptKey(s);
      int h = 17;
      switch (s.kind)
      {
        case "stash":
          {
            var sh = Sim.Stash(s.id);
            h = Mix(h, sh.State.Owned ? 1 : 0); h = Mix(h, Sim.Econ.GaragePrice); h = Mix(h, Sim.Player.PackMix);
            h = Mix(h, Sim.Bag.IsEmpty ? 1 : 0); h = Mix(h, sh.IsEmpty ? 1 : 0);
            break;
          }
        case "supplier": h = Mix(h, Sim.Clock.MinuteOfDay >= Sim.Econ.SupplierClosesMinute ? 1 : 0); h = Mix(h, Sim.Econ.BagCost); break;
        case "police": h = Mix(h, Sim.Bribed ? 1 : 0); break;
        case "vend": h = Mix(h, Sim.Wallet.LaunderRoom(s.id)); break;
        case "dealer":
          {
            var d = Sim.Dex.State;
            h = Mix(h, d.Jailed ? 1 : 0); h = Mix(h, d.Hired ? 1 : 0); h = Mix(h, Sim.Orders.Rep); h = Mix(h, d.Box); h = Mix(h, d.Stock.Count);
            break;
          }
        case "gunshop": h = Mix(h, Sim.LeftyOpen ? 1 : 0); h = Mix(h, Sim.Wanted ? 1 : 0); h = Mix(h, Sim.Player.Pistol.Owned ? 1 : 0); break;
        case "drop":
          {
            h = Mix(h, TargetOrderId);
            var o = Sim.Orders.Find(TargetOrderId);
            if (o != null) { h = Mix(h, o.Packs); h = Mix(h, o.MinMix); }
            break;
          }
      }
      return h;
    }

    string BuildPrompt(Spot s)
    {
      if (Sim.IsM1 && M1Interactions.Owns(s.kind)) return _m1.Prompt(s);
      switch (s.kind)
      {
        case "stash":
          {
            var sh = Sim.Stash(s.id);
            if (!sh.State.Owned) return Loc.Format("legacy.prompt.garage", _args.Clear().Set("interact", KeyE).Set("amount", Sim.Econ.GaragePrice));
            int mix = Sim.Player.PackMix;
            bool carrying = !Sim.Bag.IsEmpty, stored = !sh.IsEmpty;
            string action = Loc.Get(carrying ? "legacy.bench.storeAll" : stored ? "legacy.bench.take" : "legacy.bench.empty");
            return Loc.Format("legacy.prompt.bench", _args.Clear().Set("interact", KeyE).Set("pack", KeyF).Set("mixDown", KeyZ).Set("mixUp", KeyX)
              .Set("mix", mix).Set("real", 6 - mix).Set("action", action));
          }
        case "supplier": return Sim.Clock.MinuteOfDay >= Sim.Econ.SupplierClosesMinute ? Say("name.marco", "marco.closed") : Loc.Format("legacy.prompt.brick", _args.Clear().Set("interact", KeyE).Set("amount", Sim.Econ.BagCost));
        case "police": return Sim.Bribed ? Say("name.pike", "pike.bribe.done") : Loc.Format("pike.prompt", _args.Clear().Set("interact", KeyE).Set("amount", (long)C.bribePrice));
        case "vend": return Loc.Format("legacy.prompt.launder", _args.Clear().Set("interact", KeyE).Set("amount", Sim.Wallet.LaunderRoom(s.id)));
        case "dealer":
          {
            var d = Sim.Dex.State; var rr = Sim.RaidRules;
            if (d.Jailed) return Loc.Get("legacy.dex.jailed");
            if (!d.Hired) return Sim.Orders.Rep < rr.DealerRep
              ? Loc.Get("name.dex") + ": " + Loc.Format("legacy.dex.needRep", _args.Clear().Set("rep", Sim.Orders.Rep).Set("need", rr.DealerRep))
              : Loc.Format("legacy.prompt.hireDex", _args.Clear().Set("interact", KeyE).Set("amount", rr.DealerPrice));
            return Loc.Format("legacy.prompt.collectDex", _args.Clear().Set("interact", KeyE).Set("amount", d.Box).Set("count", d.Stock.Count).Set("max", rr.DealerStock));
          }
        case "gunshop":
          {
            if (!Sim.LeftyOpen) return Loc.Get("lefty.locked");
            if (Sim.Wanted) return Loc.Get("lefty.wanted");
            var cr = Sim.CombatRules;
            if (!Sim.Player.Pistol.Owned) return Loc.Format("lefty.prompt.pistol", _args.Clear().Set("interact", KeyE).Set("amount", cr.PistolPrice));
            return Loc.Format("lefty.prompt.ammo", _args.Clear().Set("interact", KeyE).Set("count", cr.AmmoRounds).Set("amount", cr.AmmoPrice));
          }
        case "ped": return Loc.Format("prompt.deal", _args.Clear().Set("interact", KeyE));
        case "loot": return KeyE + " " + Loc.Get("legacy.bench.take");  // writer: a "{interact:key} Pick up" prompt id
        case "drop":
          {
            var o = Sim.Orders.Find(TargetOrderId); if (o == null) return null;
            return Loc.Format("legacy.prompt.drop", _args.Clear().Set("interact", KeyE).Set("name", CustomerName(o.CustomerId)).Set("count", o.Packs).Set("mix", o.MinMix));
          }
      }
      return null;
    }

    // ---- input ----------------------------------------------------------------------------------

    /// <summary>Mix keys and E, after movement.</summary>
    public void TickInput(bool phoneOpen)
    {
      if (SnowInput.Pressed(K.Z)) { Sim.Bench.MixDown(Sim.Player); _x.Sfx.Play("click"); }
      if (SnowInput.Pressed(K.X)) { Sim.Bench.MixUp(Sim.Player); _x.Sfx.Play("click"); }
      if (!Packing) Sim.Bench.Cancel();
      if (!phoneOpen && SnowInput.Pressed(K.E) && Target != null) Interact(Target);
    }

    /// <summary>One fixed tick of the bench (the pack timer runs in the Sim).</summary>
    public void FixedTick(double dt)
    {
      var stash = Packing ? Sim.Stash(_packStashId) : null;
      var r = Sim.Bench.Tick(dt, Packing, Sim.Player, Sim.Bag, Sim.Wallet, stash);
      switch (r.Outcome)
      {
        case PackOutcome.NotEnoughCans:
          _x.Hud.Note(r.Available > 0 ? Loc.Format("legacy.pack.fewCans", _args.Clear().Set("count", r.Available).Set("mixDown", KeyZ)) : Loc.Get("legacy.pack.noCans"), Palette.Bad);
          _x.Sfx.Play("uiDeny");
          break;
        case PackOutcome.CantPay: _x.Hud.NoteId("legacy.pack.noCash", Palette.Bad); break;
        case PackOutcome.Packed:
          Sim.Run.RecordSpent(Sim.Econ.PackCost);
          Sim.Run.NotifyPacked();
          _x.Sfx.Play("pack"); _x.Hud.Note(Loc.Format("legacy.pack.done", _args.Clear().Set("mix", r.Mix)), Shapes.Hex("#eaf7ff"));
          break;
      }
    }

    /// <summary>The bench timer 0..1 for the HUD bar.</summary>
    public float PackProgress => (float)Sim.Bench.Progress;

    void Interact(Spot s)
    {
      if (Sim.IsM1 && M1Interactions.Owns(s.kind)) { _m1.Interact(s); return; }
      var hud = _x.Hud; var sfx = _x.Sfx;
      switch (s.kind)
      {
        case "stash":
          {
            var r = Sim.Stash(s.id).Interact(Sim.Bag, Sim.Wallet, Sim.Econ);
            switch (r.Action)
            {
              case StashAction.Bought: Sim.Run.RecordSpent(Sim.Econ.GaragePrice); hud.NoteId("legacy.garage.bought", Palette.Good); sfx.Play("cash"); break;
              case StashAction.NeedClean: hud.NoteId("legacy.garage.needClean", Palette.Bad); sfx.Play("uiDeny"); break;
              case StashAction.Stored: hud.NoteId("legacy.stash.stored", Color.white); sfx.Play("pop"); break;
              case StashAction.Took: sfx.Play("pop"); break;
            }
            return;
          }
        case "supplier":
          {
            var r = Supply.TryBuyBag(Sim.Wallet, Sim.Bag, Sim.Econ, Sim.Clock.MinuteOfDay);
            if (r == SupplyResult.BagFull) hud.NoteId("note.bagFull", Palette.Bad);
            else if (r == SupplyResult.Insufficient) { hud.NoteId("legacy.brick.broke", Palette.Bad); sfx.Play("uiDeny"); }
            else if (r == SupplyResult.Bought)
            {
              Sim.Run.RecordSpent(Sim.Econ.BagCost);
              hud.Note(Loc.Format("legacy.brick.bought", _args.Clear().Set("count", Sim.Econ.CansPerBag)), Shapes.Hex("#eaf7ff")); sfx.Play("cash");
            }
            return;
          }
        case "police":
          {
            if (Sim.Bribed) return;
            if (Sim.Bribe((long)C.bribePrice) != MoneyResult.Ok) { hud.NoteId("pike.dirty", Palette.Bad); sfx.Play("uiDeny"); return; }
            hud.Note(Say("name.pike", "pike.bribe.ok"), Palette.Good); sfx.Play("cash");
            return;
          }
        case "vend":
          {
            var r = Sim.Wallet.Launder(s.id, Sim.Clock.Day);
            if (r.Result == MoneyResult.CapReached) { hud.NoteId("prompt.launder.full", Color.white); return; }
            if (!r.Ok) { hud.NoteId("legacy.launder.noDirty", Color.white); return; }
            Sim.Run.RecordLaundered(r.DirtyIn);
            hud.Note(Loc.Format("note.laundered", _args.Clear().Set("amount", r.DirtyIn).Set("clean", r.CleanOut)), Palette.Good); sfx.Play("cash");
            return;
          }
        case "dealer":
          {
            var v = Sim.VisitDealer();
            if (v.Action == DealerAction.NeedClean) { hud.NoteId("legacy.dex.needClean", Palette.Bad); sfx.Play("uiDeny"); return; }
            if (v.Action != DealerAction.Visited) return;
            if (v.Collected > 0) { hud.Note(Loc.Format("legacy.dex.collected", _args.Clear().Set("amount", v.Collected)), Palette.Gold); sfx.Play("cash"); }
            if (v.Given > 0) { hud.Note(Loc.Format("legacy.dex.handed", _args.Clear().Set("count", v.Given))); _x.Cops.ReportDeal(); }
            return;
          }
        case "gunshop":
          {
            if (!Sim.LeftyOpen || Sim.Wanted) { sfx.Play("uiDeny"); return; }
            if (!Sim.Player.Pistol.Owned)
            {
              var r = Sim.BuyPistol();
              if (r == CombatBuy.Ok) { hud.NoteId("lefty.buy", Palette.Gold); sfx.Play("cash"); }
              else { hud.NoteId("lefty.broke", Palette.Bad); sfx.Play("uiDeny"); }
              return;
            }
            var a = Sim.BuyAmmo();
            if (a == CombatBuy.Ok) { hud.Note(Loc.Format("note.ammo.bought", _args.Clear().Set("count", Sim.CombatRules.AmmoRounds)), Palette.Good); sfx.Play("cash"); }
            else if (a == CombatBuy.Full) hud.NoteId("lefty.ammo.full", Palette.Bad);
            else { hud.NoteId("lefty.broke", Palette.Bad); sfx.Play("uiDeny"); }
            return;
          }
        case "drop":
          {
            var o = Sim.Orders.Find(TargetOrderId); if (o == null) return;
            string name = CustomerName(o.CustomerId);
            int packs = o.Packs, min = o.MinMix;
            bool m1 = Sim.IsM1;  // M1: the run reports seen-dealing itself before the hand-over
            var r = m1 ? Sim.M1.Deliver(o.Id, Sim.Events) : Sim.Run.Deliver(o.Id, Sim.Bag, Sim.Wallet, Sim.Events);
            if (!r.Ok) { hud.Note(Loc.Format("legacy.drop.wants", _args.Clear().Set("name", name).Set("count", packs).Set("mix", min)), Palette.Bad); sfx.Play("uiDeny"); return; }
            hud.Note(Loc.Format("note.order.done", _args.Clear().Set("amount", r.Pay).Set("name", name)), Palette.Gold); sfx.Play("cash");
            if (!m1 && _x.Cops.ReportDeal()) hud.NoteId("note.order.copSaw", Palette.Alert);
            return;
          }
        case "ped": _x.Street.StartDeal(s); return;
        case "loot": _x.Street.PickUp(s); return;
      }
    }
  }
}
