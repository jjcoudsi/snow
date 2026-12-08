// M1-08: stop-and-search (GAME_PLAN 9.1, 5.2): only the cop whose own meter filled stops you (BUGS H8),
// 1.6 s search, fleeing = star 1 (with LOS), find chance table, police RNG stream only.
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Police;

namespace Snow.Sim.Tests.PolicePerceptionSuite
{
  public class PerceptionSearchTests : PerceptionFixture
  {
    [TestCase(0, 0f)]
    [TestCase(1, 0.45f)]
    [TestCase(2, 0.55f)]
    [TestCase(3, 0.65f)]
    [TestCase(4, 0.75f)]
    [TestCase(5, 0.85f)]
    [TestCase(6, 0.95f)]
    [TestCase(9, 0.95f)]
    public void FindChanceTable(int specials, float chance)
    {
      Assert.That(R.Search.FindChance(specials), Is.EqualTo(chance).Within(1e-5f));
      Assert.That(Search.FindChance(T, specials), Is.EqualTo(chance).Within(1e-5f));
    }

    [Test]
    public void OnlyTheCopWhoseMeterFilledStopsYou()
    {
      var nearBlind = Cop(1, 3.5f, facingPlayer: false); // closer, but can't see
      var watcher = Cop(2, 6f);
      var townAway = Cop(3, 120f);
      Run(2f, P(inHand: true));
      Assert.That(watcher.Mode, Is.EqualTo(CopMode.Search));
      Assert.That(nearBlind.Mode, Is.EqualTo(CopMode.Patrol));
      Assert.That(townAway.Mode, Is.EqualTo(CopMode.Patrol));
      Assert.That(Drain().Exists(e => e.Kind == SimEventKind.Note && e.Text == PoliceText.Stop), Is.True);
    }

    [Test]
    public void NoStopWhileWanted()
    {
      var c = Cop(1, 5f);
      R.ReportCrime(S, CrimeKind.PunchCivilian, P(), Q);
      c.Mode = CopMode.Patrol; c.Awareness = 100f;
      Run(1f, P(inHand: true));
      Assert.That(S.AnySearching, Is.False);
      Assert.That(S.InStop, Is.False);
    }

    [Test]
    public void FullMeterButUnseenDoesNotStop()
    {
      var c = Cop(1, 5f, clear: false);
      c.Awareness = 100f;
      Run(0.5f, P());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Patrol));
    }

    PolicePlayerInput StopAt(float copX)
    {
      var c = Cop(1, copX);
      c.Awareness = 100f;
      var p = P(product: true);
      R.Tick(S, Dt, p, Q);
      Assert.That(c.Mode, Is.EqualTo(CopMode.Search));
      return p;
    }

    [Test]
    public void ComplyRunsASearchOf1Point6Seconds()
    {
      var p = StopAt(1.5f);
      R.Tick(S, Dt, p, Q);
      Assert.That(S.InStop, Is.True);
      Assert.That(S.StopCopId, Is.EqualTo(1));
      bool due = false; float t = 0f;
      while (!due && t < 5f) { due = R.Tick(S, Dt, p, Q).StopDue; t += Dt; }
      Assert.That(due, Is.True);
      Assert.That(t, Is.EqualTo(T.SearchSec).Within(Dt * 1.5f));
      var o = R.ResolveStop(S, new SimRandom(Seed).Police, 0, new List<int>(), p.Pos, Q);
      Assert.That(o.Found, Is.False);
      Assert.That(o.CopId, Is.EqualTo(1));
      Assert.That(S.Cop(1).Mode, Is.EqualTo(CopMode.Patrol));
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(0f));
      Assert.That(S.StarLevel, Is.EqualTo(0));
    }

    [Test]
    public void LooseCansAlwaysFound()
    {
      var p = StopAt(1.5f);
      R.Tick(S, Dt, p, Q);
      var o = R.ResolveStop(S, new SimRandom(Seed).Police, 1, null, p.Pos, Q);
      Assert.That(o.Found, Is.True);
    }

    [Test]
    public void EachPackWithSpecialsRollsOnceOnThePoliceStream()
    {
      var p = StopAt(1.5f);
      R.Tick(S, Dt, p, Q);
      var packs = new List<int> { 3, 0, 6, 1 };
      var rng = new SimRandom(Seed).Police;
      var mirror = new SimRandom(Seed).Police;
      bool expect = false;
      foreach (int sp in packs) if (sp > 0 && mirror.Next01() < Search.FindChance(T, sp)) expect = true;
      var o = R.ResolveStop(S, rng, 0, packs, p.Pos, Q);
      Assert.That(o.Found, Is.EqualTo(expect));
      Assert.That(rng.State, Is.EqualTo(mirror.State)); // exactly three draws, none for the empty pack
    }

    [Test]
    public void FindRateMatchesTableOverManyStops()
    {
      var rng = new SimRandom(99).Police;
      int found = 0, n = 20000;
      var pack = new List<int> { 3 };
      for (int i = 0; i < n; i++)
      {
        S.StopCopId = -1;
        if (R.ResolveStop(S, rng, 0, pack, V3.Zero, null).Found) found++;
      }
      Assert.That(found / (float)n, Is.EqualTo(0.65f).Within(0.015f));
    }

    [Test]
    public void WalkingOff4mWhileSeenIsFleeingOneStar()
    {
      var p = StopAt(1.5f);
      R.Tick(S, Dt, p, Q);
      Assert.That(S.InStop, Is.True);
      var moved = P(product: true, pos: new V3(-4.5f, 0, 0));
      R.Tick(S, Dt, moved, Q);
      Assert.That(S.StarLevel, Is.EqualTo(1));
      Assert.That(S.InStop, Is.False);
      Assert.That(S.Cop(1).Mode, Is.EqualTo(CopMode.Hostile));
      Assert.That(Drain().Exists(e => e.Kind == SimEventKind.Note && e.Text == "chip.fled"), Is.True);
    }

    [Test]
    public void SprintingOffIsFleeing()
    {
      var p = StopAt(1.5f);
      R.Tick(S, Dt, p, Q);
      R.Tick(S, Dt, P(product: true, sprint: true), Q);
      Assert.That(S.StarLevel, Is.EqualTo(0)); // reaction grace after "Hold it" (F2)
      Run(T.FleeGraceSec, P(product: true, sprint: true));
      Assert.That(S.StarLevel, Is.EqualTo(1));
    }

    [Test]
    public void StepWithin4mIsNotFleeing()
    {
      var p = StopAt(1.5f);
      R.Tick(S, Dt, p, Q);
      R.Tick(S, Dt, P(product: true, pos: new V3(-3f, 0, 0)), Q);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(S.InStop, Is.True);
    }

    [Test]
    public void FleeingUnseenGivesNoStar()
    {
      var p = StopAt(1.5f);
      R.Tick(S, Dt, p, Q);
      S.Cop(1).ClearLine = false; // ducked behind the van
      R.Tick(S, Dt, P(product: true, sprint: true, pos: new V3(-6f, 0, 0)), Q);
      Assert.That(S.StarLevel, Is.EqualTo(0));
    }

    [Test]
    public void FleeingTheWalkUpIsAlsoOneStar()
    {
      StopAt(8f); // "Hold it" from 8 m
      R.Tick(S, Dt, P(product: true, pos: new V3(-4.5f, 0, 0)), Q);
      Assert.That(S.StarLevel, Is.EqualTo(1));
    }

    [Test]
    public void SearcherOutOfSightGivesUp()
    {
      StopAt(8f);
      S.Cop(1).ClearLine = false;
      Run(T.SearcherLoseSec + 0.2f, P(product: true));
      Assert.That(S.Cop(1).Mode, Is.EqualTo(CopMode.Patrol));
      Assert.That(S.StarLevel, Is.EqualTo(0));
    }
  }
}
