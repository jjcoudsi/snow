// Snow.Sim: the whole saveable game state (ARCHITECTURE §2 rules 6, 9; network rules R1, R3, R5).
// Plain data: ids not object references, enums not mode strings, no engine types, no statics.
// Module fields are placeholders until their Wave 2/3 owners fill them (W2-04 wallet/inventory, ...).
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>Root of everything that is saved. Read-only to the Runtime; changed only by sim commands.</summary>
  [Serializable]
  public sealed class GameState
  {
    /// <summary>M1 is single player; the array exists so co-op never needs a reshape (R5).</summary>
    public const int MaxPlayers = 1;

    /// <summary>Master seed the RNG streams were derived from.</summary>
    public ulong Seed;
    public GameClock Clock;
    public SimRandom Rng;
    public PlayerState[] Players;
    public WorldState World;

    /// <summary>Player by index; null when out of range (commands carry the index, R2).</summary>
    public PlayerState Player(int index) =>
      Players != null && index >= 0 && index < Players.Length ? Players[index] : null;

    /// <summary>A fresh game from the loaded defs: start money, day and time from tuning.start,
    /// day length from tuning.clock.daySec.</summary>
    public static GameState NewGame(ulong seed, GameDefs defs)
    {
      var s = new GameState
      {
        Seed = seed,
        Rng = new SimRandom(seed),
        Clock = defs != null
          ? GameClock.StartAt(defs.Start.Day, defs.Start.TimeMinute, defs.Clock.DaySec)
          : GameClock.StartAt(1, 8 * 60),
        Players = new PlayerState[MaxPlayers],
        World = new WorldState(),
      };
      for (int i = 0; i < MaxPlayers; i++)
      {
        var p = new PlayerState { Index = i };
        if (defs != null)
        {
          p.Wallet.Dirty = defs.Start.Dirty;
          p.Wallet.Clean = defs.Start.Clean;
          p.SpawnId = defs.Start.Spawn;
          p.Inventory.PackCapacity = defs.Economy.CarryPacks;
          p.Inventory.LooseCanCapacity = defs.Economy.CarryLooseCans;
        }
        s.Players[i] = p;
      }
      return s;
    }
  }

  /// <summary>Per-player state (R5). Positions are not saved (respawn at a spot id).</summary>
  [Serializable]
  public sealed class PlayerState
  {
    public int Index;
    /// <summary>Spot id the player spawns or wakes at.</summary>
    public string SpawnId;
    public int Health = 100;
    /// <summary>Wanted stars 0..cap (police module owns the rules).</summary>
    public int Stars;
    /// <summary>Known 0..1 (police module owns the rules).</summary>
    public float Known;
    public WalletState Wallet = new WalletState();
    public InventoryState Inventory = new InventoryState();
  }

  /// <summary>Placeholder for W2-04's Wallet: whole dollars, never negative, no floats.</summary>
  [Serializable]
  public sealed class WalletState
  {
    public long Dirty;
    public long Clean;
    /// <summary>Game day the per-day limits below were last reset (SEC-03: reset on day change, never on load).</summary>
    public int LimitsDay;
    /// <summary>Clean dollars laundered today per machine id (ids, sorted for stable saves).</summary>
    public List<MachineUse> LaunderedToday = new List<MachineUse>();
  }

  [Serializable]
  public struct MachineUse
  {
    public string MachineId;
    public long Amount;
  }

  /// <summary>Placeholder for W2-04's Inventory: what the player carries, by product id.</summary>
  [Serializable]
  public sealed class InventoryState
  {
    public int PackCapacity;
    public int LooseCanCapacity;
    public List<PackStack> Packs = new List<PackStack>();
    public List<CanStack> LooseCans = new List<CanStack>();
  }

  /// <summary>Count packs of one product at one mix (special cans per pack).</summary>
  [Serializable]
  public struct PackStack
  {
    public string ProductId;
    public int Mix;
    public int Count;
  }

  [Serializable]
  public struct CanStack
  {
    public string ProductId;
    public int Count;
  }

  /// <summary>World state shared by all players. Collections hold ids and plain records only.</summary>
  [Serializable]
  public sealed class WorldState
  {
    /// <summary>Next id handed out for orders, cops, drops, ... (one counter, never reused).</summary>
    public int NextId = 1;
    /// <summary>Story/progress flags that fired (ids, kept sorted for stable saves).</summary>
    public List<string> Flags = new List<string>();

    public int AllocateId() => NextId++;

    public bool HasFlag(string id) => id != null && Flags.BinarySearch(id, StringComparer.Ordinal) >= 0;

    /// <summary>Sets a flag; false if it was already set.</summary>
    public bool SetFlag(string id)
    {
      if (id == null) return false;
      int i = Flags.BinarySearch(id, StringComparer.Ordinal);
      if (i >= 0) return false;
      Flags.Insert(~i, id);
      return true;
    }
  }
}
