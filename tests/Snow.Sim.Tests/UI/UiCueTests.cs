// M1-19 cuts: the UI sound cue UiRouter.Handle hands back with each command (the game maps it to Sfx ids).
// One cue per command: an offer is SaleOffer once, each ask step is one haggle tick with its signed step count,
// menus get nav / select / back, pause opens and resume closes.
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Customers;
using Snow.Sim.UI;

namespace Snow.Sim.Tests.UI
{
  public class UiCueTests
  {
    static readonly SaveGateResult Calm = SaveGateResult.Calm;

    sealed class Seq : IRandom
    {
      readonly float[] _v; int _i;
      public Seq(params float[] v) { _v = v; }
      public float Next01() => _v[_i++ % _v.Length];
      public int Range(int a, int b) => a;
    }

    static UiRouter SaleRouter(StreetType type, IRandom rng)
    {
      var ui = new UiRouter();
      var deal = new StreetDeal(new StreetTuning());
      var st = deal.Open(new StreetCustomer { Type = type }, "street_cut", 3, "park_west", 40, default);
      ui.Sale.Open(deal, st, new List<string> { "street_cut" }, rng, null);
      ui.SaleOpened();
      return ui;
    }

    static UiResult Do(UiRouter ui, UiCommand cmd) { ui.BeginFrame(); return ui.Handle(cmd, null, 0, 0, Calm); }

    [Test]
    public void ReadingThenOfferGivesSelectThenOneSaleOffer()
    {
      var ui = SaleRouter(StreetType.Buyer, new Seq(0f));
      Assert.That(Do(ui, UiCommand.Select).Cue, Is.EqualTo(UiCue.Select), "reading -> offering");
      var r = Do(ui, UiCommand.Select);
      Assert.That(r.Cue, Is.EqualTo(UiCue.SaleOffer));
      Assert.That(ui.Sale.Deal.Phase, Is.EqualTo(StreetDealPhase.Sold));
    }

    [Test]
    public void HaggleTicksCountStepsFromTheOpeningAsk()
    {
      var ui = SaleRouter(StreetType.Buyer, new Seq(0f));
      Do(ui, UiCommand.Select);  // offering
      var up1 = Do(ui, UiCommand.Right);
      var up2 = Do(ui, UiCommand.Right);
      var down = Do(ui, UiCommand.Left);
      Assert.That(up1.Cue, Is.EqualTo(UiCue.HaggleUp)); Assert.That(up1.CueSteps, Is.EqualTo(1));
      Assert.That(up2.Cue, Is.EqualTo(UiCue.HaggleUp)); Assert.That(up2.CueSteps, Is.EqualTo(2));
      Assert.That(down.Cue, Is.EqualTo(UiCue.HaggleDown)); Assert.That(down.CueSteps, Is.EqualTo(1));
    }

    [Test]
    public void AskAtItsFloorDenies()
    {
      var ui = SaleRouter(StreetType.Buyer, new Seq(0f));
      Do(ui, UiCommand.Select);
      UiResult r = default;
      for (int i = 0; i < 200 && r.Cue != UiCue.Deny; i++) r = Do(ui, UiCommand.Left);
      Assert.That(r.Cue, Is.EqualTo(UiCue.Deny));
      Assert.That(ui.Sale.Ask, Is.EqualTo(ui.Sale.AskStep));
    }

    [Test]
    public void TakingTheCounterIsASelectAChangedAskIsANewOffer()
    {
      var ui = SaleRouter(StreetType.Haggler, new Seq(0.99f, 0.5f));
      Do(ui, UiCommand.Select);
      Assert.That(Do(ui, UiCommand.Select).Cue, Is.EqualTo(UiCue.SaleOffer));
      Assert.That(ui.Sale.Panel, Is.EqualTo(SalePanel.Countered));
      Assert.That(Do(ui, UiCommand.Select).Cue, Is.EqualTo(UiCue.Select), "takes his number");

      ui = SaleRouter(StreetType.Haggler, new Seq(0.99f, 0.5f));
      Do(ui, UiCommand.Select); Do(ui, UiCommand.Select);
      Assert.That(ui.Sale.Panel, Is.EqualTo(SalePanel.Countered));
      Do(ui, UiCommand.Right);
      Assert.That(Do(ui, UiCommand.Select).Cue, Is.EqualTo(UiCue.SaleOffer), "a changed ask is a new offer");
    }

    [Test]
    public void WalkingAwayIsBack()
    {
      var ui = SaleRouter(StreetType.Buyer, new Seq(0f));
      Assert.That(Do(ui, UiCommand.Back).Cue, Is.EqualTo(UiCue.Back));
    }

    [Test]
    public void PauseOpensNavigatesAndResumeCloses()
    {
      var ui = new UiRouter();
      var open = Do(ui, UiCommand.Escape);
      Assert.That(open.Paused, Is.True);
      Assert.That(open.Cue, Is.EqualTo(UiCue.Open));
      Assert.That(Do(ui, UiCommand.Down).Cue, Is.EqualTo(UiCue.Nav));
      Assert.That(Do(ui, UiCommand.Up).Cue, Is.EqualTo(UiCue.Nav));
      var close = Do(ui, UiCommand.Escape);
      Assert.That(close.Menu.Kind, Is.EqualTo(MenuIntentKind.Resume));
      Assert.That(close.Cue, Is.EqualTo(UiCue.Close));
    }

    [Test]
    public void BackOnPauseRootClosesBackInASubmenuIsBack()
    {
      var ui = new UiRouter();
      Do(ui, UiCommand.Escape);
      int settings = -1;
      for (int i = 0; i < ui.Menus.Items.Count; i++) if (ui.Menus.Items[i].Action == MenuAction.OpenSettings) settings = i;
      Assert.That(settings, Is.GreaterThanOrEqualTo(0));
      ui.Menus.SetSel(settings);
      Assert.That(Do(ui, UiCommand.Select).Cue, Is.EqualTo(UiCue.Select));
      Assert.That(ui.Menus.Screen, Is.EqualTo(MenuScreen.Settings));
      Assert.That(Do(ui, UiCommand.Back).Cue, Is.EqualTo(UiCue.Back));
      Assert.That(ui.Menus.IsOpen, Is.True);
      Assert.That(Do(ui, UiCommand.Back).Cue, Is.EqualTo(UiCue.Close));
      Assert.That(ui.Menus.IsOpen, Is.False);
    }

    [Test]
    public void PhoneToggleCarriesNoCueInsideNavigates()
    {
      var ui = new UiRouter();
      var r = Do(ui, UiCommand.Phone);
      Assert.That(r.PhoneToggled, Is.True);
      Assert.That(r.Cue, Is.EqualTo(UiCue.None), "phoneOpen covers it");
      Assert.That(Do(ui, UiCommand.Right).Cue, Is.EqualTo(UiCue.Nav));
      Assert.That(Do(ui, UiCommand.Select).Cue, Is.EqualTo(UiCue.Select));
    }
  }
}
