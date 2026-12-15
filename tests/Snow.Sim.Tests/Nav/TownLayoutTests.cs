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

    [Test]
    public void FootstepSurfacesCoverTheFullGrid()
    {
      // M1 core, as PlayerMotor.SurfaceAt had it
      Assert.That(TownLayout.SurfaceAt(46f, 20f), Is.EqualTo("road"), "core road x 46");
      Assert.That(TownLayout.SurfaceAt(20f, 20f), Is.EqualTo("sidewalk"), "motel block");
      Assert.That(TownLayout.SurfaceAt(69f, 60f), Is.EqualTo("grass"), "Fountain Square");
      Assert.That(TownLayout.SurfaceAt(120f, TownLayout.Shore + 5f), Is.EqualTo("pier"));
      Assert.That(TownLayout.SurfaceAt(60f, 130f), Is.EqualTo("sand"), "the beach");
      // wave 6 districts: roads and kerbs, not sand
      Assert.That(TownLayout.SurfaceAt(-46f, 20f), Is.EqualTo("road"), "Palm Strip road x -46");
      Assert.That(TownLayout.SurfaceAt(-23f, 20f), Is.EqualTo("sidewalk"), "Palm Strip block");
      Assert.That(TownLayout.SurfaceAt(100f, -80f), Is.EqualTo("road"), "Old Side road z -80");
      Assert.That(TownLayout.SurfaceAt(276f, 60f), Is.EqualTo("road"), "Gull Point road x 276");
      Assert.That(TownLayout.SurfaceAt(250f, 60f), Is.EqualTo("sidewalk"), "Gull Point block");
      TownLayout.BlockRect(TownLayout.GullParkI, TownLayout.GullParkJ, out float x0, out float z0, out float x1, out float z1);
      Assert.That(TownLayout.SurfaceAt((x0 + x1) / 2f + 5f, (z0 + z1) / 2f + 5f), Is.EqualTo("grass"), "Gull Park");
      Assert.That(TownLayout.SurfaceAt(x0 + 0.5f, (z0 + z1) / 2f), Is.EqualTo("sidewalk"), "Gull Park's kerb ring");
      // edges: Gull Point's quay is concrete, the strip inside the west wall is sand
      Assert.That(TownLayout.SurfaceAt(220f, 130f), Is.EqualTo("sidewalk"), "Gull Point quay");
      Assert.That(TownLayout.SurfaceAt(285f, 0f), Is.EqualTo("sidewalk"), "east quay strip");
      Assert.That(TownLayout.SurfaceAt(-55f, 0f), Is.EqualTo("sand"), "inside the west wall");
    }
  }
}
