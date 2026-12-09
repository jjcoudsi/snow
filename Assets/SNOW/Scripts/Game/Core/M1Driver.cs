// PROTOTYPE - NOT FOR PRODUCTION
// M1 switch-on: the Runtime side of one M1Run tick (20 Hz). Gathers what the Runtime knows (cop
// perception, player input, the camera view test, the bench key), ticks M1Run, and acts on the result:
// cop intents and spawns through CopDirector, the bench outcome, caught / passed-out wake-ups.
// Legacy mode never touches this class.
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Story;

  public sealed class M1Driver
  {
    GameContext _x;
    int _day;  // the clock's day at the last tick: a change is the day-start autosave trigger (review M4)

    public void Init(GameContext ctx) { _x = ctx; }

    /// <summary>New M1 run: the brain's fallback door, then the morning patrols on graph nodes.</summary>
    public void ResetRun()
    {
      var pd = _x.Town.buildings["police"];
      _x.Sim.SetPoliceDoor(GameContext.ToSim(pd.door + new Vector3(0, 0, pd.outward)));
      _day = _x.Sim.State.Clock.Day;
    }

    public void FixedStep(float dt)
    {
      var sim = _x.Sim; var cops = _x.Cops; var it = _x.Interact;
      cops.FillPerception();
      var input = new M1Input
      {
        Police = cops.PlayerInput(),
        ZoneId = StreetController.ZoneAt(_x.Motor.Pos),
        PackHeld = it.Packing && it.Target != null && it.Target.id == StashState.MotelId,
        PlayerSpeedMps = _x.Motor.Speed,
        InCover = false,  // no cover volumes yet
        View = cops.View,
      };
      var r = sim.M1.Tick(input, sim.Events);
      cops.ApplyIntents(sim.M1.Intents);
      if (r.SpawnBackup) cops.SpawnBackupAt(r.BackupPos);
      if (r.PatrolsMissing > 0) cops.TopUpPatrol();
      switch (r.Pack.Outcome)
      {
        case PackOutcome.Packed: _x.Sfx.Play("pack"); break;
        case PackOutcome.NotEnoughCans: case PackOutcome.CantPay: _x.Sfx.Play("uiDeny"); break;
      }
      if (r.Caught) Wake(r.CaughtResult.WakeAt);
      else if (r.PassedOut) Wake(r.PassOut.WakeAt);
      NoteDay();
    }

    /// <summary>A new day (06:00 reset, sleep, a wake-up skip) queues the day-start autosave; the policy waits for calm.</summary>
    public void NoteDay()
    {
      int day = _x.Sim.State.Clock.Day;
      if (day == _day) return;
      _day = day;
      _x.Save.OnDayStart();
    }

    /// <summary>After caught / KO / busted / passing out: the Sim applied the loss and the time skip; the
    /// Runtime moves the player. Healing is the Sim's (AfterCaught does not heal on Busted; review M5).</summary>
    void Wake(string wakeAt)
    {
      if (wakeAt == null) return;
      if (wakeAt == "police_station") _x.Motor.Teleport(_x.View.SpotPos("pike") + new Vector3(2, 0, 0));
      else _x.Motor.PlaceAtMotel();
    }
  }
}
