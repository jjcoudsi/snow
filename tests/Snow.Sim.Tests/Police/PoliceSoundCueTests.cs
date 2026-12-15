// M1-19 cuts: the police sound cues the Sim decides. The pat-down plays three pats during the search timer
// (0.3, 0.8, 1.2 s of 1.6), the hide ring appears once, ticks once per quarter and breaks on a re-sight.
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Police;

namespace Snow.Sim.Tests.PolicePerceptionSuite
{
  public class PoliceSoundCueTests : PerceptionFixture
  {
    static List<SimEvent> Cues(List<SimEvent> all, string cue) => all.FindAll(e => e.Kind == SimEventKind.Sound && e.Cue == cue);

    CopRecord Wanted(int stars)
    {
      var c = S.AddCop(1, new V3(10f, 0, 0), CopMode.Patrol);
      c.Facing = new V2(-1, 0); c.ClearLine = true;
      var trig = stars >= 3 ? StarTrigger.ShotCopInSight : stars == 2 ? StarTrigger.PunchAnyone : StarTrigger.ResistSearch;
      R.Awareness.UpdateSight(S, P());
      R.Wanted.RaiseFloor(S, trig, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(stars));
      return c;
    }

    static void Hide(CopRecord c) { c.ClearLine = false; c.Pos = new V3(c.Pos.X + 30f, 0, c.Pos.Z); }

    [Test]
    public void SearchPatsThreeTimesDuringTheSearch()
    {
      var c = Cop(1, 1.5f);
      c.Awareness = 100f;
      var p = P(product: true);
      R.Tick(S, Dt, p, Q);  // "Hold it"
      R.Tick(S, Dt, p, Q);  // in reach: the search starts
      Assert.That(S.InStop, Is.True);
      Drain();
      var times = new List<float>();
      float t = 0f; bool due = false;
      while (!due && t < 5f)
      {
        due = R.Tick(S, Dt, p, Q).StopDue; t += Dt;
        foreach (var e in Cues(Drain(), PoliceText.CueSearchPat)) times.Add(t);
      }
      Assert.That(due, Is.True);
      Assert.That(times.Count, Is.EqualTo(3), "one pat per mark");
      Assert.That(times[0], Is.EqualTo(0.3f).Within(Dt * 1.5f));
      Assert.That(times[1], Is.EqualTo(0.8f).Within(Dt * 1.5f));
      Assert.That(times[2], Is.EqualTo(1.2f).Within(Dt * 1.5f));
    }

    [Test]
    public void NoPatsWithoutAStop()
    {
      Cop(1, 6f);
      Run(3f, P());
      Assert.That(Cues(Drain(), PoliceText.CueSearchPat), Is.Empty);
    }

    [Test]
    public void HideRingEntersOnceAndTicksEachQuarterOnce()
    {
      var c = Wanted(1);  // T = 10 s
      Hide(c);
      Run(0.5f + 9.8f, P());
      var ev = Drain();
      Assert.That(Cues(ev, PoliceText.CueHideEnter).Count, Is.EqualTo(1));
      var ticks = Cues(ev, PoliceText.CueHideTick);
      Assert.That(ticks.ConvertAll(e => e.Value), Is.EqualTo(new List<int> { 1, 2, 3 }));
      Run(0.4f, P());  // the 4th quarter fills and drops the star
      ev = Drain();
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(Cues(ev, PoliceText.CueHideTick).ConvertAll(e => e.Value), Is.EqualTo(new List<int> { 4 }));
      Assert.That(Cues(ev, PoliceText.CueHideEnter), Is.Empty);
    }

    [Test]
    public void ResightBreaksTheHide()
    {
      var c = Wanted(3);
      Hide(c);
      Run(0.5f + 3f, P());
      Assert.That(S.Searching, Is.True);
      Drain();
      c.Pos = new V3(5, 0, 0); c.ClearLine = true;  // within 8 m: instant
      Run(0.2f, P());
      Assert.That(S.Searching, Is.False);
      Assert.That(Cues(Drain(), PoliceText.CueHideBroken).Count, Is.EqualTo(1));
    }

    [Test]
    public void CuesCarryNoPositionSoTheyPlayIn2D()
    {
      var c = Wanted(1);
      Hide(c);
      Run(0.5f + 3f, P(pos: new V3(4f, 0, 7f)));
      foreach (var e in Drain())
        if (e.Kind == SimEventKind.Sound && (e.Cue == PoliceText.CueHideEnter || e.Cue == PoliceText.CueHideTick))
          Assert.That(e.Pos.X == 0f && e.Pos.Z == 0f, Is.True, e.ToString());
    }
  }
}
