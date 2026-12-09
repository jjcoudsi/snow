// PROTOTYPE - NOT FOR PRODUCTION
// W2-09 / M1: what you are looking at and what E / F / Z / X do there. Every rule is a Sim command (Stash,
// M1Run.Deliver, Lefty via SimHost, the street via StreetController; Dex, bed, Pike and the machines via
// M1Interactions); this class picks the target, shows the prompt and the notes. The bench timer runs in M1Run.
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
    }

    Spot LookTarget(out int orderId)
    {
      orderId = 0;
      Vector3 fwd = _x.Look.Forward, pos = _x.Motor.Pos;
      Spot best = null; float bestScore = 1e9f;
      foreach (var s in _x.View.Spots) Score(s, pos, fwd, ref best, ref bestScore);
      if (_x.Street.CanDeal) { var peds = _x.Street.Spots; for (int i = 0; i < peds.Count; i++) Score(peds[i], pos, fwd, ref best, ref bestScore); }
      if (_x.Street.CanSellToSteve) Score(_x.Street.SteveSpot, pos, fwd, ref best, ref bestScore);
      { var loot = _x.Street.Loot; for (int i = 0; i < loot.Count; i++) Score(loot[i], pos, fwd, ref best, ref bestScore); }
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
      if (M1Interactions.Owns(s.kind)) return _m1.PromptKey(s);
      int h = 17;
      switch (s.kind)
      {
        case "stash":
          {
            var sh = Sim.Stash(s.id);
            h = Mix(h, Sim.Player.PackMix);
            h = Mix(h, Sim.Bag.IsEmpty ? 1 : 0); h = Mix(h, sh.IsEmpty ? 1 : 0);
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
      if (M1Interactions.Owns(s.kind)) return _m1.Prompt(s);
      switch (s.kind)
      {
        case "stash":
          {
            var sh = Sim.Stash(s.id);
            int mix = Sim.Player.PackMix;
            bool carrying = !Sim.Bag.IsEmpty, stored = !sh.IsEmpty;
            string action = Loc.Get(carrying ? "legacy.bench.storeAll" : stored ? "legacy.bench.take" : "legacy.bench.empty");
            return Loc.Format("legacy.prompt.bench", _args.Clear().Set("interact", KeyE).Set("pack", KeyF).Set("mixDown", KeyZ).Set("mixUp", KeyX)
              .Set("mix", mix).Set("real", 6 - mix).Set("action", action));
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
        case "loot": return Loc.Format("world.prompt.pickup", _args.Clear().Set("interact", KeyE));
        case "steve": return Loc.Format("prompt.handover", _args.Clear().Set("interact", KeyE).Set("count", 1));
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
      // bench through M1Run only (TD sign-off)
      if (SnowInput.Pressed(K.Z)) { Sim.M1.MixDown(); _x.Sfx.Play("click"); }
      if (SnowInput.Pressed(K.X)) { Sim.M1.MixUp(); _x.Sfx.Play("click"); }
      if (!Packing) Sim.M1.CancelPack();
      if (!phoneOpen && SnowInput.Pressed(K.E) && Target != null) Interact(Target);
    }

    /// <summary>The bench timer 0..1 for the HUD bar.</summary>
    public float PackProgress => (float)Sim.Bench.Progress;

    void Interact(Spot s)
    {
      if (M1Interactions.Owns(s.kind)) { _m1.Interact(s); return; }
      var hud = _x.Hud; var sfx = _x.Sfx;
      switch (s.kind)
      {
        case "stash":
          {
            var r = Sim.Stash(s.id).Interact(Sim.Bag, Sim.Wallet, Sim.Econ);
            switch (r.Action)
            {
              case StashAction.Stored: hud.NoteId("legacy.stash.stored", Color.white); sfx.Play("pop"); break;
              case StashAction.Took: sfx.Play("pop"); break;
            }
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
            if (a == CombatBuy.Ok) { hud.Note(Loc.Format("note.ammo.bought", _args.Clear().Set("count", Sim.CombatRules.AmmoRounds)), Palette.Good); sfx.Play("register"); }
            else if (a == CombatBuy.Full) hud.NoteId("lefty.ammo.full", Palette.Bad);
            else { hud.NoteId("lefty.broke", Palette.Bad); sfx.Play("uiDeny"); }
            return;
          }
        case "drop":
          {
            var o = Sim.Orders.Find(TargetOrderId); if (o == null) return;
            string name = CustomerName(o.CustomerId);
            int packs = o.Packs, min = o.MinMix;
            var r = Sim.M1.Deliver(o.Id, Sim.Events);  // the run reports seen-dealing itself before the hand-over
            if (!r.Ok) { hud.Note(Loc.Format("legacy.drop.wants", _args.Clear().Set("name", name).Set("count", packs).Set("mix", min)), Palette.Bad); sfx.Play("uiDeny"); return; }
            hud.Note(Loc.Format("note.order.done", _args.Clear().Set("amount", r.Pay).Set("name", name)), Palette.Gold); sfx.Play("cash");
            return;
          }
        case "ped": _x.Street.StartDeal(s); return;
        case "loot": _x.Street.PickUp(s); return;
        case "steve": _x.Street.SellToSteve(); return;
      }
    }
  }
}
