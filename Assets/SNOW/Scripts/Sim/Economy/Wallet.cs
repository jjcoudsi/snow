// Snow.Sim economy: dirty/clean wallet with guards and day-stamped laundering caps (W2-04, M1-02).
// Ported from SnowGame.Spend/SpendClean, the vend-machine Interact case and StartNextDay's cap reset.
// M1 (GAME_PLAN 7.1): street spending takes dirty only, clean is never spent silently; laundering is
// 0.85 per dirty dollar, capped on DIRTY IN per machine per limits day (06:00 rollover), min $2.
// Money is long whole dollars: no NaN, no fractions; every change is checked for <= 0 and overflow.
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  public enum MoneyResult
  {
    Ok,
    /// <summary>Amount was zero or negative.</summary>
    InvalidAmount,
    Insufficient,
    /// <summary>The add would pass long.MaxValue; nothing changed.</summary>
    Overflow,
    UnknownMachine,
    /// <summary>The machine took its daily cap already.</summary>
    CapReached,
    NoDirtyCash,
    /// <summary>Less than EconomyRules.LaunderMinDirty would go in.</summary>
    BelowMinimum,
  }

  public readonly struct LaunderResult
  {
    public readonly MoneyResult Result;
    public readonly long DirtyIn, CleanOut;
    public LaunderResult(MoneyResult result, long dirtyIn, long cleanOut) { Result = result; DirtyIn = dirtyIn; CleanOut = cleanOut; }
    public bool Ok => Result == MoneyResult.Ok;
  }

  /// <summary>ARCHITECTURE §4 wallet contract.</summary>
  public interface IWallet
  {
    long Dirty { get; }
    long Clean { get; }
    /// <summary>False on amount ≤ 0 or not enough money.</summary>
    bool TrySpend(long amount, bool cleanOnly = false);
    void Earn(long dirtyAmount);
    /// <summary>Clean dollars received; capped per machine per game day.</summary>
    long Launder(string machineId, long maxAmount);
    void NewDay(int day);
  }

  /// <summary>Rules over one player's <see cref="WalletState"/>. Holds no state of its own.</summary>
  public sealed class Wallet : IWallet
  {
    public readonly WalletState State;
    public readonly EconomyRules Rules;

    public Wallet(WalletState state, EconomyRules rules)
    {
      State = state ?? throw new ArgumentNullException(nameof(state));
      Rules = rules ?? throw new ArgumentNullException(nameof(rules));
    }

    public long Dirty => State.Dirty;
    public long Clean => State.Clean;
    /// <summary>Dirty + clean, saturating at long.MaxValue.</summary>
    public long Total => State.Dirty > long.MaxValue - State.Clean ? long.MaxValue : State.Dirty + State.Clean;

    /// <summary>cleanOnly: clean must cover it. Otherwise legacy: dirty + clean; M1: dirty only.</summary>
    public bool CanAfford(long amount, bool cleanOnly = false) =>
      amount > 0 && (cleanOnly ? State.Clean >= amount : Rules.LegacyRules ? Total >= amount : State.Dirty >= amount);

    bool IWallet.TrySpend(long amount, bool cleanOnly) => TrySpend(amount, cleanOnly) == MoneyResult.Ok;

    /// <summary>Legacy: today's Spend, dirty first then the rest from clean. M1: street money, dirty only
    /// (clean is never spent silently). cleanOnly = clean only (today's SpendClean, Pike's fee).</summary>
    public MoneyResult TrySpend(long amount, bool cleanOnly = false)
    {
      if (amount <= 0) return MoneyResult.InvalidAmount;
      if (!CanAfford(amount, cleanOnly)) return MoneyResult.Insufficient;
      if (cleanOnly) { State.Clean -= amount; return MoneyResult.Ok; }
      long fromDirty = Math.Min(State.Dirty, amount);
      State.Dirty -= fromDirty;
      State.Clean -= amount - fromDirty;
      return MoneyResult.Ok;
    }

    void IWallet.Earn(long dirtyAmount) => Earn(dirtyAmount);

    /// <summary>Adds street (dirty) money. Rejects ≤ 0 and anything that would overflow.</summary>
    public MoneyResult Earn(long dirtyAmount)
    {
      if (dirtyAmount <= 0) return MoneyResult.InvalidAmount;
      if (dirtyAmount > long.MaxValue - State.Dirty) return MoneyResult.Overflow;
      State.Dirty += dirtyAmount;
      return MoneyResult.Ok;
    }

    /// <summary>Today's blackout: lose floor(dirty × share). Returns the dollars lost.</summary>
    public long LoseDirtyShare(int basisPoints) => LoseDirtyShare(basisPoints, 0);

    /// <summary>Lose floor(dirty × share), but never leave less than <paramref name="keepAtLeast"/> dirty
    /// (GAME_PLAN 6.1 pass-out and 7.5 caught: "never below $50"). Returns the dollars lost.</summary>
    public long LoseDirtyShare(int basisPoints, long keepAtLeast)
    {
      if (State.Dirty <= 0) return 0;
      long lost = Prices.MulBpFloor(State.Dirty, basisPoints > EconomyRules.BasisPoints ? EconomyRules.BasisPoints : basisPoints);
      long room = State.Dirty - Math.Max(0, keepAtLeast);
      if (lost > room) lost = room > 0 ? room : 0;
      State.Dirty -= lost;
      return lost;
    }

    // ---- laundering -------------------------------------------------------------------------------

    /// <summary>Starts a new day's limits when <paramref name="day"/> is later than the stamp. A load or an
    /// earlier day never resets (SEC-03).</summary>
    public void NewDay(int day)
    {
      if (day <= State.LimitsDay) return;
      State.LimitsDay = day;
      State.LaunderedToday.Clear();
    }

    /// <summary>Dirty dollars this machine took today (0 for an unknown id).</summary>
    public long LaunderedToday(string machineId)
    {
      int i = Find(machineId);
      return i >= 0 ? State.LaunderedToday[i].Amount : 0;
    }

    /// <summary>Dirty dollars the machine still takes today.</summary>
    public long LaunderRoom(string machineId) =>
      Math.Max(0, Rules.LaunderCapPerMachinePerDay - LaunderedToday(machineId));

    long IWallet.Launder(string machineId, long maxAmount) => Launder(machineId, State.LimitsDay, maxAmount).CleanOut;

    /// <summary>Launder at a clock time: the limits day comes from <see cref="EconomyRules.LimitsDayAt"/>
    /// (M1 rolls over at 06:00).</summary>
    public LaunderResult LaunderAt(string machineId, long totalGameSeconds, long maxAmount = long.MaxValue) =>
      Launder(machineId, Rules.LimitsDayAt(totalGameSeconds), maxAmount);

    /// <summary>
    /// Today's vend machine: put min(room, dirty, max) dirty in, get floor(in × rate) clean out. The cap is
    /// stamped with <paramref name="today"/>, so a new game day resets it even if NewDay was missed.
    /// </summary>
    public LaunderResult Launder(string machineId, int today, long maxAmount = long.MaxValue)
    {
      if (!Rules.IsLaunderMachine(machineId)) return new LaunderResult(MoneyResult.UnknownMachine, 0, 0);
      if (maxAmount <= 0) return new LaunderResult(MoneyResult.InvalidAmount, 0, 0);
      NewDay(today);
      long room = LaunderRoom(machineId);
      long amount = Math.Min(Math.Min(room, State.Dirty), maxAmount);
      if (amount <= 0) return new LaunderResult(room <= 0 ? MoneyResult.CapReached : MoneyResult.NoDirtyCash, 0, 0);
      if (amount < Rules.LaunderMinDirty) return new LaunderResult(MoneyResult.BelowMinimum, 0, 0);
      long got = Prices.MulBpFloor(amount, Rules.LaunderRateBp);
      if (got > long.MaxValue - State.Clean) return new LaunderResult(MoneyResult.Overflow, 0, 0);
      State.Dirty -= amount;
      State.Clean += got;
      AddUse(machineId, amount);
      return new LaunderResult(MoneyResult.Ok, amount, got);
    }

    int Find(string machineId)
    {
      List<MachineUse> list = State.LaunderedToday;
      for (int i = 0; i < list.Count; i++) if (string.Equals(list[i].MachineId, machineId, StringComparison.Ordinal)) return i;
      return -1;
    }

    void AddUse(string machineId, long amount)
    {
      List<MachineUse> list = State.LaunderedToday;
      int i = Find(machineId);
      if (i >= 0) { list[i] = new MachineUse { MachineId = machineId, Amount = list[i].Amount + amount }; return; }
      int at = 0;
      while (at < list.Count && string.CompareOrdinal(list[at].MachineId, machineId) < 0) at++;
      list.Insert(at, new MachineUse { MachineId = machineId, Amount = amount });
    }

    /// <summary>True when the state could have come from these rules (for the save validator).</summary>
    public static bool IsValid(WalletState s)
    {
      if (s == null || s.Dirty < 0 || s.Clean < 0 || s.LaunderedToday == null) return false;
      foreach (var u in s.LaunderedToday) if (u.MachineId == null || u.Amount < 0) return false;
      return true;
    }
  }
}
