// Wave 6 "bigger Bayview": the grid grew around the M1 core without moving it, and the districts map onto the
// M1 saturation zones exactly as StreetController.ZoneAt did before (docs/studio/wave6/BIGGER_TOWN.md).
using NUnit.Framework;
using Snow.Sim.Nav;

namespace Snow.Sim.Tests.Nav
{
  public class TownLayoutTests
  {
    [Test]
    public void CoreRoadsAreWhereM1BuiltThem()
    {
      Assert.That(TownLayout.CoreRoadXs(), Is.EqualTo(new[] { 0f, 46f, 92f, 138f, 184f }));
      Assert.That(TownLayout.CoreRoadZs(), Is.EqualTo(new[] { 0f, 40f, 80f, 120f }));
      Assert.That(TownLayout.Shore, Is.EqualTo(136f), "beach, pier and Marco stay put");
      Assert.That(TownLayout.PierX, Is.EqualTo(120f));
    }

    [Test]
    public void FullGridIsAboutThreeTimesTheM1Area()
    {
      Assert.That(TownLayout.RoadXs(), Is.EqualTo(new[] { -46f, 0f, 46f, 92f, 138f, 184f, 230f, 276f }));
      Assert.That(TownLayout.RoadZs(), Is.EqualTo(new[] { -120f, -80f, -40f, 0f, 40f, 80f, 120f }));
      float m1 = (196f - -12f) * (TownLayout.Shore - -12f);
      float now = (TownLayout.MaxX - TownLayout.MinX) * (TownLayout.Shore - TownLayout.MinZ);
      Assert.That(now / m1, Is.GreaterThan(2.9f));
      Assert.That(TownLayout.BlockCols * TownLayout.BlockRows, Is.EqualTo(42));
    }

    [Test]
    public void CoreZonesUnchanged()
    {
      // the pre-wave-6 ZoneAt rules, sampled at each core block centre
      for (int i = 0; i < 4; i++)
        for (int j = 0; j < 3; j++)
        {
          float x = 46f * i + 23f, z = 40f * j + 20f;
          string old = x > 138f ? TownLayout.DepotFlats : z > 80f ? TownLayout.Boardwalk : (z < 40f && x < 92f) ? TownLayout.SunriseRow : TownLayout.FountainSquare;
          Assert.That(TownLayout.DistrictAt(x, z), Is.EqualTo(old), $"block {i},{j}");
          Assert.That(TownLayout.ZoneOf(TownLayout.DistrictAt(x, z)), Is.EqualTo(old));
        }
      Assert.That(TownLayout.DistrictAt(120f, 145f), Is.EqualTo(TownLayout.Boardwalk), "the pier");
    }

    [Test]
    public void NewDistrictsSellIntoM1Zones()
    {
      Assert.That(TownLayout.DistrictAt(-23f, 60f), Is.EqualTo(TownLayout.PalmStrip));
      Assert.That(TownLayout.DistrictAt(250f, -60f), Is.EqualTo(TownLayout.GullPoint));
      Assert.That(TownLayout.DistrictAt(100f, -60f), Is.EqualTo(TownLayout.OldSide));
      foreach (string d in new[] { TownLayout.PalmStrip, TownLayout.GullPoint, TownLayout.OldSide })
        Assert.That(new[] { TownLayout.SunriseRow, TownLayout.FountainSquare, TownLayout.Boardwalk, TownLayout.DepotFlats },
          Does.Contain(TownLayout.ZoneOf(d)), d);
    }

    [Test]
    public void ParksAreTheOnlyOpenBlocks()
    {
      Assert.That(TownLayout.HasBuilding(TownLayout.CoreI0 + 1, TownLayout.CoreJ0 + 1), Is.False, "Fountain Square");
      Assert.That(TownLayout.HasBuilding(TownLayout.GullParkI, TownLayout.GullParkJ), Is.False, "Gull Park");
      Assert.That(TownLayout.HasBuilding(TownLayout.CoreI0, TownLayout.CoreJ0), Is.True, "motel block");
    }
  }
}
