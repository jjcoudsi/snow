// Snow.Sim: the whole saveable game state (ARCHITECTURE §2 rules 6, 9; network rules R1, R3, R5).
// Plain data: ids not object references, enums not mode strings, no engine types, no statics.
// Module fields are filled by their Wave 2/3 owners (W2-04: wallet, inventory, stashes, pack mix; rules in Sim/Economy, Sim/Product).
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
    /// <summary>Real seconds of play (added by the sim tick; shown in the save slot list).</summary>
    public double PlaySeconds;
    public GameClock Clock;
    public SimRandom Rng;
    public PlayerState[] Players;
    public WorldState World;
    /// <summary>Police module state (W2-07, Sim/Police).</summary>
    public Snow.Sim.Police.PoliceState Police = new Snow.Sim.Police.PoliceState();
    /// <summary>Phone orders and reputation (W2-05, Sim/Customers).</summary>
    public CustomersState Customers = new CustomersState();
    /// <summary>Street selling progress (M1-06, Sim/Customers/Pedestrians.cs).</summary>
    public Snow.Sim.Customers.StreetState Street = new Snow.Sim.Customers.StreetState();
    /// <summary>Stash raids (W2-06, Sim/Raids; off unless RaidRules.RaidsEnabled).</summary>
    public RaidsState Raids = new RaidsState();
    /// <summary>The hired dealer (W2-06, Sim/Raids/Dealer.cs).</summary>
    public DealerState Dealer = new DealerState();
    /// <summary>Demand saturation per zone and product (M1-02, Sim/Economy/Saturation.cs).</summary>
    public SaturationState Saturation = new SaturationState();
    /// <summary>Story, inbox, jobs and day stats (W2-08, Sim/Story).</summary>
    public Snow.Sim.Story.StoryState Story = new Snow.Sim.Story.StoryState();
    /// <summary>Dex's front, payback and Bond (M1-03, Sim/Story).</summary>
    public Snow.Sim.Story.DexState Dex = new Snow.Sim.Story.DexState();
    public Snow.Sim.Story.OpeningState Opening = new Snow.Sim.Story.OpeningState();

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
          p.PackMix = defs.Economy.MixDefault;
        }
        p.Wallet.LimitsDay = s.Clock.Day;
        s.Players[i] = p;
      }
      s.World.Stashes.Add(new StashState { Id = StashState.MotelId, Owned = true });
      return s;
    }

    /// <summary>
    /// A fresh game on explicit economy rules (W2-04): start cash, carry limits, default mix, motel owned.
    /// </summary>
    public static GameState NewGame(ulong seed, GameDefs defs, EconomyRules rules)
    {
      var s = NewGame(seed, defs);
      if (rules == null) return s;
      foreach (var p in s.Players)
      {
        p.Wallet.Dirty = rules.StartDirty;
        p.Wallet.Clean = rules.StartClean;
        p.Inventory.PackCapacity = rules.CarryPacks;
        p.Inventory.LooseCanCapacity = rules.CarryCans;
        p.PackMix = rules.MixDefault;
      }
      if (rules.HasGarage && s.World.FindStash(StashState.GarageId) == null)
        s.World.Stashes.Add(new StashState { Id = StashState.GarageId, Owned = false });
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
    /// <summary>Pistol magazine, reserve and reload (Sim/Combat owns the rules).</summary>
    public Snow.Sim.Combat.PistolState Pistol = new Snow.Sim.Combat.PistolState();
    /// <summary>Wanted stars 0..cap (police module owns the rules).</summary>
    public int Stars;
    /// <summary>Known 0..1 (police module owns the rules).</summary>
    public float Known;
    /// <summary>Worn outfit: 0 Starter jacket, 1 Beach tee, 2 Night hoodie (GAME_PLAN 10.3).</summary>
    public int Outfit;
    public WalletState Wallet = new WalletState();
    public InventoryState Inventory = new InventoryState();
    /// <summary>Special cans per pack the bench packs next (Z/X). Range comes from EconomyRules.</summary>
    public int PackMix = 3;
    /// <summary>Product id the bench packs next (Q at the bench, M1-02); null = the rules' default product.</summary>
    public string PackProduct;
  }

  /// <summary>Wallet data (rules in Sim/Economy/Wallet.cs): whole dollars, never negative, no floats.</summary>
  [Serializable]
  public sealed class WalletState
  {
    public long Dirty;
    public long Clean;
    /// <summary>Game day the per-day limits below were last reset (SEC-03: reset on day change, never on load).</summary>
    public int LimitsDay;
    /// <summary>Dirty dollars put through each machine on <see cref="LimitsDay"/> (ids, sorted for stable saves).
    /// The cap counts dirty in (decided).</summary>
    public List<MachineUse> LaunderedToday = new List<MachineUse>();
  }

  [Serializable]
  public struct MachineUse
  {
    public string MachineId;
    public long Amount;
  }

  /// <summary>What the player carries, by product id (rules in Sim/Product/Inventory.cs). Lists are kept
  /// sorted (product id, then mix) with no zero counts, so equal bags save identically.</summary>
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

  /// <summary>A bench stash (rules in Sim/Product/Stash.cs). No carry limit; heat is today's raid meter.</summary>
  [Serializable]
  public sealed class StashState
  {
    public const string MotelId = "motel";
    public const string GarageId = "garage";

    public string Id;
    public bool Owned;
    public List<PackStack> Packs = new List<PackStack>();
    public List<CanStack> LooseCans = new List<CanStack>();
    /// <summary>Raid heat (not money). Packing and stored stock raise it; the raid module reads it.</summary>
    public double Heat;
  }

  /// <summary>Order board state (rules in Sim/Customers/OrderBoard.cs). Orders hold ids only.</summary>
  [Serializable]
  public sealed class CustomersState
  {
    public List<Order> Orders = new List<Order>();
    /// <summary>Real seconds until the next order roll (today's nextOrder).</summary>
    public double NextOrderSec = 4;
    /// <summary>Orders begin after the first pack ever packed (today's firstOrder).</summary>
    public bool Started;
    /// <summary>Today's rep: +1 per delivery, −1 per missed order, never below 0.</summary>
    public int Rep;
    /// <summary>Order id counter used only when no WorldState is given to the board.</summary>
    public int NextLocalId = 1;
    /// <summary>Trusted regulars: trust, tiers, windows (M1-07, Sim/Customers/Regulars.cs).</summary>
    public RegularsState Regulars = new RegularsState();
    /// <summary>M2a appointments counters (Sim/Customers/AppointmentRules.cs); untouched while tuning.features.m2 is off.</summary>
    public AppointmentsState Appointments = new AppointmentsState();
    public Snow.Sim.Events.EventsState Events = new Snow.Sim.Events.EventsState();
    public Snow.Sim.UI.PhoneReadMarks ReadMarks = new Snow.Sim.UI.PhoneReadMarks();
  }

  /// <summary>Raid state (rules in Sim/Raids/RaidSystem.cs). At most one raid at a time.</summary>
  [Serializable]
  public sealed class RaidsState
  {
    /// <summary>The scheduled or running raid, or null.</summary>
    public RaidState Active;
    /// <summary>Squad cop ids still chasing the player after their raid; removed once they stand down (G-05).</summary>
    public List<int> Leftover = new List<int>();
  }

  [Serializable]
  public sealed class RaidState
  {
    public string StashId;
    /// <summary>Raid time, absolute game seconds.</summary>
    public long At;
    public bool SquadSent;
    /// <summary>Squad cop ids (PoliceState.Cops) and each one's spot at the stash, same order.</summary>
    public List<int> Squad = new List<int>();
    public List<V3> Targets = new List<V3>();
    /// <summary>Real seconds spent past raid time waiting for the squad (AI-08 timeout).</summary>
    public double OverdueSec;
  }

  /// <summary>Dealer state (rules in Sim/Raids/Dealer.cs).</summary>
  [Serializable]
  public sealed class DealerState
  {
    public bool Hired, Jailed;
    /// <summary>Packs he holds, oldest first (one per entry, Count = 1).</summary>
    public List<PackStack> Stock = new List<PackStack>();
    /// <summary>Dirty dollars waiting for collection.</summary>
    public long Box;
    /// <summary>Real seconds toward the next sale.</summary>
    public double Timer;
  }

  /// <summary>World state shared by all players. Collections hold ids and plain records only.</summary>
  [Serializable]
  public sealed class WorldState
  {
    /// <summary>Next id handed out for orders, cops, drops, ... (one counter, never reused).</summary>
    public int NextId = 1;
    /// <summary>Story/progress flags that fired (ids, kept sorted for stable saves).</summary>
    public List<string> Flags = new List<string>();
    /// <summary>Bench stashes by id (motel first).</summary>
    public List<StashState> Stashes = new List<StashState>();

    public StashState FindStash(string id)
    {
      if (id == null) return null;
      foreach (var st in Stashes) if (st.Id == id) return st;
      return null;
    }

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
