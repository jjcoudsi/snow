// PROTOTYPE - NOT FOR PRODUCTION
// M1 E actions (qa triage N1): InteractionSystem asks this first for the kinds it owns. Everything goes
// through M1Run: Dex (intro talk → FinishIntro, mercy front, pay back → payback talk, bag shop, sunset gate
// talk → FinishGate), Room 7's bed (Sleep), Pike's filing fee (BribePike), laundering (Launder), and Marco
// (not in M1: the pier stall opens at M2, so no prompt). Lefty, the drops, peds and the bench keep their
// shared handlers in InteractionSystem (already M1-aware).
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Police;
  using Snow.Sim.Story;
  using Snow.Sim.Text;

  public sealed class M1Interactions
  {
    const string KeyE = "[E]";  // loc-ok: key glyph (as InteractionSystem)

    GameContext _x;
    readonly LocArgs _args = new LocArgs(4);
    int _shopIdx;

    public void Init(GameContext x) { _x = x; }

    SimHost Sim => _x.Sim;
    M1Run R => _x.Sim.M1;

    /// <summary>The kinds this class owns in M1.</summary>
    public static bool Owns(string kind) =>
      kind == "dealer" || kind == "supplier" || kind == "police" || kind == "vend" || kind == "bed" || kind == "garage" || kind == "wardrobe";

    static int Mix(int h, long v) => unchecked(h * 31 + (int)v ^ (int)(v >> 32));

    /// <summary>A hash of what the prompt for s depends on (prompt caching).</summary>
    public int PromptKey(Spot s)
    {
      var r = R; int h = 23;
      h = Mix(h, r.Wallet.Dirty); h = Mix(h, r.Wallet.Clean); h = Mix(h, Sim.Clock.MinuteOfDay / 5);
      h = Mix(h, r.Dex.State.Owed); h = Mix(h, r.Dex.ShopOpen ? 1 : 0); h = Mix(h, _shopIdx);
      h = Mix(h, r.Opening.Fired(Beat.DexFront) ? 1 : 0); h = Mix(h, r.GateTalkPending ? 1 : 0);
      h = Mix(h, Sim.Police.Known > 0f ? 1 : 0); h = Mix(h, Sim.Police.LastBribeDay);
      h = Mix(h, r.Bag.PackCount); h = Mix(h, r.Bag.LooseCans);  // mercy front reads what you hold (review L6)
      if (s.kind == "vend") h = Mix(h, r.Wallet.LaunderRoom(s.id));
      return h;
    }

    public string Prompt(Spot s)
    {
      var r = R;
      switch (s.kind)
      {
        case "dealer":
          {
            if (!r.Dex.IsAvailable(Sim.Clock)) return null;
            if (TalkDue() || Mercy() == DexResult.Ok) return Talk("name.dex");
            long owed = r.Dex.State.Owed;
            if (owed > 0 && r.Dex.TakesPayment(Sim.Clock)) return Loc.Format("dex.payback.prompt", _args.Clear().Set("interact", KeyE).Set("amount", PayAmount()));
            if (!r.Dex.ShopOpen) return Talk("name.dex");
            var p = ShopProduct();
            return p == null ? Talk("name.dex") : Loc.Format("dex.shop.prompt", _args.Clear().Set("interact", KeyE).Set("product", ProductName(p.Id)).Set("amount", p.BagCost));
          }
        case "wardrobe": return Loc.Format("prompt.wardrobe", _args.Clear().Set("interact", KeyE));
        case "bed":
          if (!r.Day.CanSleep(Sim.Clock)) return Loc.Format("prompt.sleep.tooEarly", _args.Clear().Set("time", r.Day.M1Rules.SleepFrom));
          return Loc.Format("prompt.sleep", _args.Clear().Set("interact", KeyE));
        case "police":
          {
            var ps = Sim.Police;
            if (ps.StarLevel > 0) return Loc.Get("pike.wanted");
            if (ps.LastBribeDay == Sim.Clock.Day) return Loc.Get("pike.bribe.done");
            if (ps.Known <= 0f) return Loc.Get("pike.notKnown");
            return Loc.Format("pike.prompt", _args.Clear().Set("interact", KeyE).Set("amount", r.Police.M1Tuning.PikeBribeCost));
          }
        case "vend":
          {
            long room = r.Wallet.LaunderRoom(s.id);
            if (room <= 0) return Loc.Get("prompt.launder.full");
            long amount = System.Math.Min(room, r.Wallet.Dirty);
            if (amount < r.Econ.LaunderMinDirty) return Loc.Format("prompt.launder.min", _args.Clear().Set("amount", r.Econ.LaunderMinDirty));
            return Loc.Format("prompt.launder", _args.Clear().Set("interact", KeyE).Set("amount", amount).Set("clean", Prices.MulBpFloor(amount, r.Econ.LaunderRateBp)));
          }
      }
      return null;  // supplier (M2), garage (M2)
    }

    public void Interact(Spot s)
    {
      var r = R; var ev = Sim.Events; var hud = _x.Hud; var sfx = _x.Sfx;
      switch (s.kind)
      {
        case "dealer":
          {
            if (!r.Dex.IsAvailable(Sim.Clock)) { sfx.Play("uiDeny"); return; }
            var talk = r.TalkToDex(ev);
            if (talk != null) { StartTalk(talk, s); return; }
            if (Mercy() == DexResult.Ok) { if (r.MercyFront(ev) == DexResult.Ok) sfx.Play("pop"); return; }
            if (r.Dex.State.Owed > 0 && r.Dex.TakesPayment(Sim.Clock))  // before Day 2 07:00 the shop is next (M1-24)
            {
              long amt = PayAmount();
              if (amt <= 0 || r.Wallet.Dirty <= 0) { hud.NoteId("dex.shop.broke", Palette.Bad); sfx.Play("uiDeny"); return; }
              Conversation after;
              var paid = r.PayDex(amt, ev, out after);
              if (paid.Result != DexResult.Ok) { sfx.Play("uiDeny"); return; }  // TooEarly etc.: Dex's own note says why
              sfx.Play("cash");
              if (paid.OwedAfter > 0) hud.Note(Loc.Format("dex.payback.partial", _args.Clear().Set("amount", paid.Paid).Set("owed", paid.OwedAfter)), Palette.Gold);
              if (after != null) StartTalk(after, s);
              return;
            }
            if (!r.Dex.ShopOpen) { hud.NoteId("dex.shop.locked", Palette.Bad); sfx.Play("uiDeny"); return; }
            var p = ShopProduct(); if (p == null) return;
            var res = r.BuyBag(p.Id, ev);
            if (res == DexResult.Ok) { sfx.Play("cash"); _shopIdx++; }
            else if (res == DexResult.BagFull) hud.NoteId("dex.shop.full", Palette.Bad);
            else if (res == DexResult.NoCash) { hud.NoteId("dex.shop.broke", Palette.Bad); sfx.Play("uiDeny"); }
            else if (res == DexResult.ShopLocked) { hud.NoteId("dex.shop.locked", Palette.Bad); sfx.Play("uiDeny"); }
            return;
          }
        case "wardrobe":
          {
            // cycle to the next outfit; unseen cuts Known (and helps an escape) once per episode
            bool seen = false; var cops = Sim.Police.Cops;
            for (int i = 0; i < cops.Count; i++) if (cops[i].Sees) { seen = true; break; }
            var o = r.ChangeOutfit((Sim.Player.Outfit + 1) % M1Run.OutfitCount, seen, ev);
            if (o.Outcome != OutfitOutcome.Changed) { sfx.Play("uiDeny"); return; }
            sfx.Play("pop");
            hud.NoteId(seen ? "note.outfit.seen" : "note.outfit.changed", seen ? Palette.Bad : Palette.Good);
            return;
          }
        case "bed":
          {
            if (!r.Day.CanSleep(Sim.Clock)) { sfx.Play("uiDeny"); return; }
            var sl = r.Sleep(ev);
            if (!sl.Ok) { sfx.Play("uiDeny"); return; }
            _x.Motor.PlaceAtMotel();  // Room 7 spawn when built (PlayerMotor); Sleep healed per SleepResult.HealFull
            _x.M1.NoteDay();
            return;
          }
        case "police":
          {
            var b = r.BribePike(ev);
            switch (b)
            {
              case BribeResult.Ok: hud.Note(Say("name.pike", "pike.bribe.ok"), Palette.Good); sfx.Play("cash"); break;
              case BribeResult.CantAfford: hud.NoteId(r.Wallet.Clean > 0 ? "pike.dirty.b" : "pike.dirty", Palette.Bad); sfx.Play("uiDeny"); break;
              case BribeResult.Wanted: hud.NoteId("pike.wanted", Palette.Bad); sfx.Play("uiDeny"); break;
              case BribeResult.NotKnown: hud.NoteId("pike.notKnown", Color.white); break;
              case BribeResult.AlreadyToday: hud.NoteId("pike.bribe.done", Color.white); break;
            }
            return;
          }
        case "vend":
          {
            var l = r.Launder(s.id);
            if (l.Result == MoneyResult.CapReached) { hud.NoteId("prompt.launder.full", Color.white); return; }
            if (!l.Ok) { sfx.Play("uiDeny"); return; }
            hud.Note(Loc.Format("note.laundered", _args.Clear().Set("amount", l.DirtyIn).Set("clean", l.CleanOut)), Palette.Good); sfx.Play("cash");
            return;
          }
      }
    }

    void StartTalk(Conversation talk, Spot s)
    {
      var r = R; var ev = Sim.Events;
      _x.Talk.Start(talk, s.pos, pick =>
      {
        if (talk == Conversation.Intro)
        {
          var res = r.FinishIntro(pick, ev);  // a failed front re-offers the talk; say why (review L7)
          if (res == DexResult.BagFull) { _x.Hud.NoteId("dex.shop.full", Palette.Bad); _x.Sfx.Play("uiDeny"); }
        }
        else if (talk == Conversation.Gate) r.FinishGate(pick, ev);
      });
    }

    bool TalkDue()
    {
      var r = R;
      if (r.Opening.Fired(Beat.OpeningTexts) && !r.Opening.Fired(Beat.DexFront)) return true;
      return r.GateTalkPending && Sim.Clock.MinuteOfDay >= M1Run.GateTalkFromMinute;
    }

    DexResult Mercy() => R.Dex.MercyEligibility(R.Wallet.State, R.Bag.State, Sim.State.World.Stashes, Sim.Clock.TotalSeconds);

    long PayAmount() { long owed = R.Dex.State.Owed, dirty = R.Wallet.Dirty; return dirty > 0 ? System.Math.Min(owed, dirty) : owed; }

    ProductEconomy ShopProduct()
    {
      var list = R.Econ.Products; int n = list.Count;
      for (int k = 0; k < n; k++) { var p = list[(_shopIdx + k) % n]; if (p.CanBuyBag && R.Dex.SellsBag(p.Id)) { _shopIdx = (_shopIdx + k) % n; return p; } }
      return null;
    }

    string Talk(string nameId) => Loc.Format("prompt.talk", _args.Clear().Set("interact", KeyE).Set("name", Loc.Get(nameId)));
    static string Say(string speakerId, string lineId) => Loc.Get(speakerId) + ": “" + Loc.Get(lineId) + "”";
    static string ProductName(string id) { string k = "product." + id; return Loc.Has(k) ? Loc.Get(k) : id; }  // loc-ok: id prefix
  }
}
