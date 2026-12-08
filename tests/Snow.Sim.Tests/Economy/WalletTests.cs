using NUnit.Framework;

namespace Snow.Sim.Tests.Economy
{
  public class WalletTests
  {
    static Wallet Make(long dirty, long clean, EconomyRules r = null) =>
      new Wallet(new WalletState { Dirty = dirty, Clean = clean, LimitsDay = 1 }, r ?? EconomyRules.Legacy());

    [Test]
    public void SpendTakesDirtyFirstThenClean()
    {
      var w = Make(100, 50);
      Assert.That(w.TrySpend(120), Is.EqualTo(MoneyResult.Ok));
      Assert.That(w.Dirty, Is.EqualTo(0));
      Assert.That(w.Clean, Is.EqualTo(30));
    }

    [Test]
    public void SpendCleanOnlyNeverTouchesDirty()
    {
      var w = Make(1000, 100);
      Assert.That(w.TrySpend(150, cleanOnly: true), Is.EqualTo(MoneyResult.Insufficient));
      Assert.That(w.Dirty, Is.EqualTo(1000));
      Assert.That(w.TrySpend(100, cleanOnly: true), Is.EqualTo(MoneyResult.Ok));
      Assert.That(w.Clean, Is.EqualTo(0));
      Assert.That(w.Dirty, Is.EqualTo(1000));
    }

    [TestCase(0L)]
    [TestCase(-1L)]
    [TestCase(long.MinValue)]
    public void SpendRejectsZeroAndNegative(long amount)
    {
      var w = Make(500, 500);
      Assert.That(w.TrySpend(amount), Is.EqualTo(MoneyResult.InvalidAmount));
      Assert.That(w.TrySpend(amount, cleanOnly: true), Is.EqualTo(MoneyResult.InvalidAmount));
      Assert.That(w.Dirty, Is.EqualTo(500));
      Assert.That(w.Clean, Is.EqualTo(500));
    }

    [Test]
    public void SpendMoreThanYouHaveChangesNothing()
    {
      var w = Make(100, 79);
      Assert.That(w.TrySpend(180), Is.EqualTo(MoneyResult.Insufficient));
      Assert.That(w.Dirty, Is.EqualTo(100));
      Assert.That(w.Clean, Is.EqualTo(79));
      Assert.That(((IWallet)w).TrySpend(180), Is.False);
    }

    [Test]
    public void SpendExactBalanceLeavesZeroNeverNegative()
    {
      var w = Make(3, 0);
      Assert.That(w.TrySpend(3), Is.EqualTo(MoneyResult.Ok));
      Assert.That(w.Dirty, Is.EqualTo(0));
      Assert.That(w.TrySpend(1), Is.EqualTo(MoneyResult.Insufficient));
      Assert.That(Wallet.IsValid(w.State), Is.True);
    }

    [TestCase(0L)]
    [TestCase(-50L)]
    public void EarnRejectsZeroAndNegative(long amount)
    {
      var w = Make(10, 0);
      Assert.That(w.Earn(amount), Is.EqualTo(MoneyResult.InvalidAmount));
      Assert.That(w.Dirty, Is.EqualTo(10));
    }

    [Test]
    public void EarnRejectsOverflowAndKeepsBalance()
    {
      var w = Make(long.MaxValue - 5, 0);
      Assert.That(w.Earn(6), Is.EqualTo(MoneyResult.Overflow));
      Assert.That(w.Dirty, Is.EqualTo(long.MaxValue - 5));
      Assert.That(w.Earn(5), Is.EqualTo(MoneyResult.Ok));
      Assert.That(w.Dirty, Is.EqualTo(long.MaxValue));
    }

    [Test]
    public void TotalSaturatesInsteadOfWrapping()
    {
      var w = Make(long.MaxValue, long.MaxValue);
      Assert.That(w.Total, Is.EqualTo(long.MaxValue));
      Assert.That(w.TrySpend(long.MaxValue), Is.EqualTo(MoneyResult.Ok));
      Assert.That(w.Dirty, Is.EqualTo(0));
      Assert.That(w.Clean, Is.EqualTo(long.MaxValue));
    }

    [Test]
    public void BlackoutLosesFlooredShareOfDirtyOnly()
    {
      // Today: lost = floor(dirty * deathCashLoss 0.3)
      var w = Make(1001, 200);
      long lost = w.LoseDirtyShare(EconomyRules.Legacy().BlackoutDirtyLossBp);
      Assert.That(lost, Is.EqualTo(300));
      Assert.That(w.Dirty, Is.EqualTo(701));
      Assert.That(w.Clean, Is.EqualTo(200));
      Assert.That(Make(long.MaxValue, 0).LoseDirtyShare(3000), Is.EqualTo(2767011611056432742L)); // no overflow
      Assert.That(Make(100, 0).LoseDirtyShare(-5), Is.EqualTo(0));
    }

    [Test]
    public void IsValidRejectsNegativeState()
    {
      Assert.That(Wallet.IsValid(new WalletState { Dirty = -1 }), Is.False);
      Assert.That(Wallet.IsValid(new WalletState { Clean = -1 }), Is.False);
      Assert.That(Wallet.IsValid(null), Is.False);
      Assert.That(Wallet.IsValid(new WalletState()), Is.True);
    }

    [Test]
    public void WalletIsIntegerOnly()
    {
      foreach (var f in typeof(WalletState).GetFields())
        Assert.That(f.FieldType, Is.Not.EqualTo(typeof(float)).And.Not.EqualTo(typeof(double)), f.Name);
      Assert.That(typeof(WalletState).GetField("Dirty").FieldType, Is.EqualTo(typeof(long)));
      Assert.That(typeof(WalletState).GetField("Clean").FieldType, Is.EqualTo(typeof(long)));
    }

    [Test]
    public void PackValueAndDealerPayoutMatchToday()
    {
      var r = EconomyRules.Legacy();
      // PackValue = 10 + 42 * mix
      Assert.That(Prices.PackValue(r, 0), Is.EqualTo(10));
      Assert.That(Prices.PackValue(r, 3), Is.EqualTo(136));
      Assert.That(Prices.PackValue(r, 6), Is.EqualTo(262));
      // Dex: floor(value * 0.75)
      Assert.That(Prices.DealerPayout(r, 2), Is.EqualTo(70));  // 94 * 0.75 = 70.5
      Assert.That(Prices.DealerPayout(r, 3), Is.EqualTo(102));
    }
  }

  public class LaunderingTests
  {
    static Wallet Make(long dirty, int day = 1) =>
      new Wallet(new WalletState { Dirty = dirty, LimitsDay = day }, EconomyRules.Legacy());

    [Test]
    public void LaunderPaysFlooredRateAndCountsDirtyAgainstCap()
    {
      var w = Make(1000);
      LaunderResult r = w.Launder("v1", today: 1);
      Assert.That(r.Result, Is.EqualTo(MoneyResult.Ok));
      Assert.That(r.DirtyIn, Is.EqualTo(450));
      Assert.That(r.CleanOut, Is.EqualTo(360));
      Assert.That(w.Dirty, Is.EqualTo(550));
      Assert.That(w.Clean, Is.EqualTo(360));
      Assert.That(w.LaunderedToday("v1"), Is.EqualTo(450));
    }

    [Test]
    public void LaunderFloorsOddAmounts()
    {
      var w = Make(7);
      Assert.That(w.Launder("v2", 1).CleanOut, Is.EqualTo(5)); // floor(7 * 0.8) = 5
      Assert.That(w.Dirty, Is.EqualTo(0));
    }

    [Test]
    public void CapIsPerMachineAndFullMachineRefuses()
    {
      var w = Make(2000);
      Assert.That(w.Launder("v1", 1).DirtyIn, Is.EqualTo(450));
      Assert.That(w.Launder("v1", 1).Result, Is.EqualTo(MoneyResult.CapReached));
      Assert.That(w.Launder("v2", 1).DirtyIn, Is.EqualTo(450));
      Assert.That(w.Launder("v3", 1).DirtyIn, Is.EqualTo(450));
      Assert.That(w.Dirty, Is.EqualTo(650));
      Assert.That(w.LaunderRoom("v1"), Is.EqualTo(0));
    }

    [Test]
    public void PartialUseLeavesRoomAndMaxAmountIsRespected()
    {
      var w = Make(1000);
      Assert.That(w.Launder("v1", 1, maxAmount: 100).DirtyIn, Is.EqualTo(100));
      Assert.That(w.LaunderRoom("v1"), Is.EqualTo(350));
      Assert.That(w.Launder("v1", 1).DirtyIn, Is.EqualTo(350));
    }

    [Test]
    public void FullMachineReportedBeforeEmptyPocket()
    {
      // Today: room <= 0 → "machine is full", else amount <= 0 → "no dirty cash".
      var w = Make(450);
      w.Launder("v1", 1);
      Assert.That(w.Dirty, Is.EqualTo(0));
      Assert.That(w.Launder("v1", 1).Result, Is.EqualTo(MoneyResult.CapReached));
      Assert.That(w.Launder("v2", 1).Result, Is.EqualTo(MoneyResult.NoDirtyCash));
    }

    [Test]
    public void CapResetsOnTheNextDay()
    {
      var w = Make(2000);
      w.Launder("v1", 1);
      Assert.That(w.Launder("v1", 1).Result, Is.EqualTo(MoneyResult.CapReached));
      LaunderResult r = w.Launder("v1", today: 2);
      Assert.That(r.Result, Is.EqualTo(MoneyResult.Ok));
      Assert.That(r.DirtyIn, Is.EqualTo(450));
      Assert.That(w.State.LimitsDay, Is.EqualTo(2));
    }

    [Test]
    public void NewDayResetsButSameDayOrEarlierDoesNot()
    {
      var w = Make(2000, day: 3);
      w.Launder("v1", 3);
      w.NewDay(3); // reload on the same day: no reset (SEC-03)
      Assert.That(w.LaunderRoom("v1"), Is.EqualTo(0));
      w.NewDay(2); // clock going backwards never refills
      Assert.That(w.LaunderRoom("v1"), Is.EqualTo(0));
      Assert.That(w.Launder("v1", 2).Result, Is.EqualTo(MoneyResult.CapReached));
      w.NewDay(4);
      Assert.That(w.LaunderRoom("v1"), Is.EqualTo(450));
      Assert.That(w.State.LaunderedToday, Is.Empty);
    }

    [Test]
    public void DayStampSurvivesACopyOfTheState()
    {
      // What a save/load round trip keeps: the stamp and the per-machine amounts.
      var w = Make(2000, day: 5);
      w.Launder("v2", 5, 300);
      var copy = new WalletState { Dirty = w.State.Dirty, Clean = w.State.Clean, LimitsDay = w.State.LimitsDay };
      copy.LaunderedToday.AddRange(w.State.LaunderedToday);
      var loaded = new Wallet(copy, EconomyRules.Legacy());
      Assert.That(loaded.LaunderRoom("v2"), Is.EqualTo(150));
      Assert.That(loaded.Launder("v2", 5).DirtyIn, Is.EqualTo(150));
    }

    [Test]
    public void UnknownMachineAndBadAmountsAreRefused()
    {
      var w = Make(1000);
      Assert.That(w.Launder("v9", 1).Result, Is.EqualTo(MoneyResult.UnknownMachine));
      Assert.That(w.Launder(null, 1).Result, Is.EqualTo(MoneyResult.UnknownMachine));
      Assert.That(w.Launder("v1", 1, 0).Result, Is.EqualTo(MoneyResult.InvalidAmount));
      Assert.That(w.Launder("v1", 1, -10).Result, Is.EqualTo(MoneyResult.InvalidAmount));
      Assert.That(w.Dirty, Is.EqualTo(1000));
    }

    [Test]
    public void MinimumDirtyFromRules()
    {
      var r = EconomyRules.Legacy();
      r.LaunderMinDirty = 2;
      var w = new Wallet(new WalletState { Dirty = 1, LimitsDay = 1 }, r);
      Assert.That(w.Launder("v1", 1).Result, Is.EqualTo(MoneyResult.BelowMinimum));
      Assert.That(w.Dirty, Is.EqualTo(1));
    }

    [Test]
    public void MachineUsesStaySortedById()
    {
      var w = Make(2000);
      w.Launder("v3", 1, 10); w.Launder("v1", 1, 10); w.Launder("v2", 1, 10); w.Launder("v1", 1, 5);
      Assert.That(w.State.LaunderedToday.ConvertAll(u => u.MachineId), Is.EqualTo(new[] { "v1", "v2", "v3" }));
      Assert.That(w.LaunderedToday("v1"), Is.EqualTo(15));
    }

    [Test]
    public void InterfaceLaunderUsesStampedDay()
    {
      IWallet w = Make(100, day: 2);
      Assert.That(w.Launder("v1", 50), Is.EqualTo(40));
      Assert.That(w.Dirty, Is.EqualTo(50));
    }
  }
}
