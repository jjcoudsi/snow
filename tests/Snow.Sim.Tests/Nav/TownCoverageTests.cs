// Wave 6 "bigger Bayview" follow-ups (docs/studio/wave6/BIGGER_TOWN.md): every walkable point of the 3x town sells
// into a real saturation zone, the dev teleports for the new districts land on open ground, and the Old Side
// backyards and Gull Point's container yards are the escape rules' alley volumes.
using System;
using NUnit.Framework;
using Snow.Sim.Customers;
using Snow.Sim.Dev;
using Snow.Sim.Nav;
using Snow.Sim.Tests.Core;

namespace Snow.Sim.Tests.Nav
{
  public class TownCoverageTests
  {
    /// <summary>Inside a solid lot: a HasBuilding block's BuildingInset rectangle, grown by the agent radius.</summary>
    static bool InSolidLot(float x, float z)
    {
      for (int i = 0; i < TownLayout.BlockCols; i++)
        for (int j = 0; j < TownLayout.BlockRows; j++)
        {
          if (!TownLayout.HasBuilding(i, j)) continue;
          TownLayout.BlockRect(i, j, out float x0, out float z0, out float x1, out float z1);
          float m = TownLayout.BuildingInset - TownLayout.AgentRadius;
          if (x > x0 + m && x < x1 - m && z > z0 + m && z < z1 - m) return true;
        }
      return false;
    }

    [Test]
    public void EveryWalkablePointSellsIntoASaturationZone()
    {
      GameDefs d = DefsLoader.Load(TuningTests.ReadData);
      EconomyRules econ = EconomyRules.FromDefs(d);
      StreetTuning street = StreetTuning.FromDefs(d);
      int samples = 0, oldSide = 0, gullPoint = 0, palmStrip = 0;
      for (float x = TownLayout.MinX; x <= TownLayout.MaxX; x += 2f)
        for (float z = TownLayout.MinZ; z <= TownLayout.Shore; z += 2f)
        {
          if (InSolidLot(x, z)) continue;  // inside a building lot: never stood on (yards and backyards included anyway below)
          Check(x, z);
        }
      // the hiding areas sit inside solid lots: sample them too
      for (float x = TownLayout.MinX; x <= TownLayout.MaxX; x += 2f)
        for (float z = TownLayout.MinZ; z <= TownLayout.Shore; z += 2f)
          if (TownLayout.InHidingArea(x, z)) Check(x, z);
      // the pier deck
      for (float z = TownLayout.PierStartZ; z <= TownLayout.PierEndZ; z += 1f) Check(TownLayout.PierLaneX, z);

      Assert.That(samples, Is.GreaterThan(10000));
      Assert.That(oldSide, Is.GreaterThan(0)); Assert.That(gullPoint, Is.GreaterThan(0)); Assert.That(palmStrip, Is.GreaterThan(0));

      void Check(float x, float z)
      {
        samples++;
        string district = TownLayout.DistrictAt(x, z);
        string zone = TownLayout.ZoneOf(district);
        Assert.That(zone, Is.Not.Null.And.Not.Empty, $"({x}, {z}) {district}");
        Assert.That(econ.SaturationZones, Does.Contain(zone), $"({x}, {z}) {district} -> {zone} is not a tuning.saturation zone");
        if (district == TownLayout.OldSide) { oldSide++; Assert.That(zone, Is.EqualTo(TownLayout.SunriseRow)); }
        else if (district == TownLayout.GullPoint) { gullPoint++; Assert.That(zone, Is.EqualTo(TownLayout.DepotFlats)); Assert.That(street.RiskyZones, Does.Contain(zone)); }
        else if (district == TownLayout.PalmStrip) { palmStrip++; Assert.That(zone, Is.EqualTo(TownLayout.Boardwalk)); Assert.That(street.BusyZones, Does.Contain(zone)); }
      }
    }

    [Test]
    public void DistrictTeleportsLandOnOpenGroundInsideTheTown()
    {
      Assert.That(DevCommands.DistrictSpots.Count, Is.EqualTo(8));
      foreach (string id in DevCommands.DistrictSpots)
      {
        Assert.That(DevCommands.KeySpots, Does.Contain(id), id + " has a panel button");
        Assert.That(DevCommands.TryDistrictSpot(id, out float x, out float z), Is.True, id);
        Assert.That(x, Is.InRange(TownLayout.MinX + 1f, TownLayout.MaxX - 1f), id);
        Assert.That(z, Is.InRange(TownLayout.MinZ + 1f, TownLayout.Shore - 1f), id);
        Assert.That(InSolidLot(x, z), Is.False, id + " is inside a building lot");
        string surf = TownLayout.SurfaceAt(x, z);
        Assert.That(surf, Is.EqualTo(TownLayout.SurfSidewalk).Or.EqualTo(TownLayout.SurfGrass), $"{id} ({x}, {z}) is on {surf}");
        Assert.That(TownLayout.DistrictAt(x, z), Is.AnyOf(TownLayout.PalmStrip, TownLayout.OldSide, TownLayout.GullPoint), id);
      }
      // on the quay, clear of the three container stacks (TownDistricts.Waterfront: x 205 / 228 / 262, 6.1 m long)
      DevCommands.TryDistrictSpot("quay", out float qx, out _);
      foreach (float cx in new[] { 205f, 228f, 262f }) Assert.That(Math.Abs(qx - cx), Is.GreaterThan(3.05f + 1f));
      Assert.That(DevCommands.TryDistrictSpot("motel", out _, out _), Is.False, "core spots stay Runtime spots");
    }

    [Test]
    public void BackyardsAndContainerYardsAreAlleyVolumes()
    {
      Assert.That(TownLayout.HouseLotCount, Is.EqualTo(7));
      Assert.That(TownLayout.YardLotCount, Is.EqualTo(4));
      for (int k = 0; k < TownLayout.HouseLotCount; k++)
      {
        TownLayout.HouseLot(k, out int i, out int j, out int face);
        Assert.That(TownLayout.HasBuilding(i, j), Is.True);
        TownLayout.BackyardRect(i, j, face, out float x0, out float z0, out float x1, out float z1);
        float cx = (x0 + x1) / 2f;
        // the back half (behind the houses, before the hedge) is in; the front sidewalk is out
        float back = face > 0 ? z0 + 3f : z1 - 3f;
        Assert.That(TownLayout.InHidingArea(cx, back), Is.True, $"backyard {i},{j}");
        TownLayout.BlockRect(i, j, out _, out float bz0, out _, out float bz1);
        float front = face > 0 ? bz1 - 1f : bz0 + 1f;
        Assert.That(TownLayout.InHidingArea(cx, front), Is.False, $"front sidewalk {i},{j}");
        Assert.That(TownLayout.DistrictAt(cx, back), Is.EqualTo(TownLayout.OldSide));
      }
      for (int k = 0; k < TownLayout.YardLotCount; k++)
      {
        TownLayout.YardLot(k, out int i, out int j);
        TownLayout.YardRect(i, j, out float x0, out float z0, out float x1, out float z1);
        Assert.That(TownLayout.InHidingArea((x0 + x1) / 2f, (z0 + z1) / 2f), Is.True, $"yard {i},{j}");
        Assert.That(TownLayout.DistrictAt(x0 + 1f, z0 + 1f), Is.EqualTo(TownLayout.GullPoint));
      }
      // nothing in the core, on the roads, in the parks or outside the town
      Assert.That(TownLayout.InHidingArea(23f, 20f), Is.False, "motel block");
      Assert.That(TownLayout.InHidingArea(69f, 60f), Is.False, "Fountain Square");
      Assert.That(TownLayout.InHidingArea(69f, -60f), Is.False, "Gull Park");
      Assert.That(TownLayout.InHidingArea(46f, -60f), Is.False, "road x 46");
      Assert.That(TownLayout.InHidingArea(-200f, -200f), Is.False);
      Assert.That(TownLayout.InHidingArea(TownLayout.PierX, TownLayout.PierCentreZ), Is.False);
      // the lookup is the one Escape reads
      Assert.That(TownLayout.HouseLotFace(3, 2), Is.EqualTo(-1));
      Assert.That(TownLayout.IsYardLot(5, 4), Is.True);
      Assert.That(TownLayout.IsYardLot(5, 3), Is.False, "warehouse bay 4");
    }
  }
}
