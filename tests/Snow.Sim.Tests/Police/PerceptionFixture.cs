// M1-08 test fixture: M1 police rules loaded from the real police.json, on the police RNG stream.
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Police;
using Snow.Sim.Tests.Core;

namespace Snow.Sim.Tests.PolicePerceptionSuite
{
  public abstract class PerceptionFixture
  {
    protected PoliceRules R;
    protected PerceptionTuning T;
    protected PoliceState S;
    protected EventQueue Q;
    protected const float Dt = 0.05f;
    protected const ulong Seed = 1234;

    [SetUp]
    public void SetUpRules()
    {
      GameDefs defs = DefsLoader.Load(TuningTests.ReadData);
      Assert.That(defs.Data.HasFile("police"), Is.True);
      R = PoliceRules.ForM1(defs, new SimRandom(Seed).Police);
      T = R.M1Tuning;
      S = new PoliceState();
      Q = new EventQueue();
    }

    /// <summary>Player at the origin.</summary>
    protected static PolicePlayerInput P(bool product = false, bool inHand = false, bool gun = false, bool sprint = false,
                                         bool crouch = false, bool trespass = false, bool lightsOut = false, V3 pos = default) =>
      new PolicePlayerInput { Pos = pos, HasProduct = product || inHand, ProductInHand = inHand, GunInHand = gun,
                              Sprinting = sprint, Crouched = crouch, Trespassing = trespass, LightsOut = lightsOut };

    /// <summary>A cop on the +x axis. facingPlayer: looks toward -x (at the origin); otherwise looks away (+x).</summary>
    protected CopRecord Cop(int id, float x, bool facingPlayer = true, bool clear = true, CopMode mode = CopMode.Patrol)
    {
      var c = S.AddCop(id, new V3(x, 0, 0), mode);
      c.Facing = facingPlayer ? new V2(-1, 0) : new V2(1, 0);
      c.ClearLine = clear;
      return c;
    }

    protected void Run(float seconds, PolicePlayerInput p)
    {
      int n = (int)System.Math.Round(seconds / Dt);
      for (int i = 0; i < n; i++) R.Tick(S, Dt, p, Q);
    }

    protected List<SimEvent> Drain() { var l = new List<SimEvent>(); Q.Drain(l); return l; }
  }
}
