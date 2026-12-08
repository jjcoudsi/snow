using System.Collections.Generic;
using NUnit.Framework;

namespace Snow.Sim.Tests.Core
{
  public class SimRandomTests
  {
    [Test]
    public void Pcg32MatchesReferenceVector()
    {
      // pcg32-demo (pcg-random.org) seeded with initstate 42, initseq 54.
      var r = new Pcg32(42UL, 54UL);
      uint[] expected = { 0xa15c02b7u, 0x7b47f409u, 0xba1d3330u, 0x83d2f293u, 0xbfa4784bu, 0xcbed606eu };
      foreach (uint e in expected) Assert.That(r.NextUInt(), Is.EqualTo(e));
    }

    [Test]
    public void SameSeedSameSequence()
    {
      var a = new SimRandom(12345UL);
      var b = new SimRandom(12345UL);
      for (int i = 0; i < 1000; i++)
      {
        Assert.That(a.World.NextUInt(), Is.EqualTo(b.World.NextUInt()));
        Assert.That(a.Combat.Range(-5, 17), Is.EqualTo(b.Combat.Range(-5, 17)));
        Assert.That(a.Street.Next01(), Is.EqualTo(b.Street.Next01()));
      }
    }

    [Test]
    public void DifferentSeedsDiffer()
    {
      var a = new SimRandom(1UL).World;
      var b = new SimRandom(2UL).World;
      int same = 0;
      for (int i = 0; i < 100; i++) if (a.NextUInt() == b.NextUInt()) same++;
      Assert.That(same, Is.LessThan(3));
    }

    [Test]
    public void StreamsAreIndependentOfEachOther()
    {
      // Drawing from combat (or creating a new stream) must not change world's sequence.
      var quiet = new SimRandom(777UL);
      var busy = new SimRandom(777UL);
      for (int i = 0; i < 500; i++) busy.Combat.NextUInt();
      busy.Stream("brand_new_stream").NextUInt();
      for (int i = 0; i < 200; i++) Assert.That(busy.World.NextUInt(), Is.EqualTo(quiet.World.NextUInt()));
    }

    [Test]
    public void StreamDependsOnlyOnSeedAndName()
    {
      var a = new SimRandom(99UL);
      var lateCreated = a.Stream("zzz_late");
      var fresh = SimRandom.Create(99UL, "zzz_late");
      for (int i = 0; i < 50; i++) Assert.That(lateCreated.NextUInt(), Is.EqualTo(fresh.NextUInt()));
    }

    [Test]
    public void NamedStreamsDifferFromEachOther()
    {
      var r = new SimRandom(5UL);
      var seen = new HashSet<uint>();
      foreach (string name in RngStreams.Default) Assert.That(seen.Add(r.Stream(name).NextUInt()), Is.True, name);
    }

    [Test]
    public void StateRestoreReplaysExactly()
    {
      var r = new SimRandom(2024UL);
      for (int i = 0; i < 37; i++) r.Police.NextUInt();
      RngState saved = r.GetState(RngStreams.Police);
      var first = new List<uint>();
      for (int i = 0; i < 100; i++) first.Add(r.Police.NextUInt());

      Assert.That(r.SetState(RngStreams.Police, saved), Is.True);
      for (int i = 0; i < 100; i++) Assert.That(r.Police.NextUInt(), Is.EqualTo(first[i]));
    }

    [Test]
    public void StateStringRoundTripsAndRejectsGarbage()
    {
      var st = new SimRandom(3UL).Story.State;
      Assert.That(RngState.TryParse(st.ToString(), out RngState back), Is.True);
      Assert.That(back, Is.EqualTo(st));
      Assert.That(RngState.TryParse(null, out _), Is.False);
      Assert.That(RngState.TryParse("nope", out _), Is.False);
      Assert.That(RngState.TryParse("0000000000000001:0000000000000002", out _), Is.False, "even increment");
      Assert.That(RngState.TryParse("zzzzzzzzzzzzzzzz:0000000000000003", out _), Is.False);
    }

    [Test]
    public void JsonSaveRestoreContinuesEveryStream()
    {
      var r = new SimRandom(0xDEADBEEFUL);
      for (int i = 0; i < 10; i++) { r.World.NextUInt(); r.Events.NextUInt(); }
      r.Stream("extra").NextUInt();
      string json = r.ToJson().ToJson();

      Assert.That(JsonReader.TryParse(json, out JsonNode node, out string err), Is.True, err);
      Assert.That(SimRandom.TryFromJson(node, out SimRandom restored, out err), Is.True, err);
      Assert.That(restored.Seed, Is.EqualTo(r.Seed));
      foreach (string name in r.Names)
        for (int i = 0; i < 20; i++)
          Assert.That(restored.Stream(name).NextUInt(), Is.EqualTo(r.Stream(name).NextUInt()), name);
      Assert.That(restored.ToJson().ToJson(), Is.EqualTo(r.ToJson().ToJson()), "save -> load -> save is byte-identical");
    }

    [Test]
    public void TryFromJsonRejectsBadData()
    {
      Assert.That(SimRandom.TryFromJson(JsonNode.From(3), out _, out _), Is.False);
      Assert.That(SimRandom.TryFromJson(JsonReader.ParseOrNull("{\"seed\":\"xyz\"}"), out _, out _), Is.False);
      Assert.That(SimRandom.TryFromJson(JsonReader.ParseOrNull(
        "{\"seed\":\"0000000000000001\",\"streams\":{\"world\":\"bad\"}}"), out _, out string err), Is.False);
      Assert.That(err, Does.Contain("world"));
    }

    [Test]
    public void RangesStayInBounds()
    {
      var r = new SimRandom(8UL).World;
      for (int i = 0; i < 20000; i++)
      {
        int v = r.Range(-3, 4);
        Assert.That(v, Is.InRange(-3, 3));
        float f = r.Next01();
        Assert.That(f, Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
        double d = r.NextDouble();
        Assert.That(d, Is.GreaterThanOrEqualTo(0d).And.LessThan(1d));
        Assert.That(r.NextInt(7), Is.InRange(0, 6));
        Assert.That(r.Range(2.5f, 3.5f), Is.GreaterThanOrEqualTo(2.5f).And.LessThan(3.5f));
      }
      Assert.That(r.Range(5, 5), Is.EqualTo(5));
      Assert.That(r.Range(5, 1), Is.EqualTo(5));
      Assert.That(r.NextInt(0), Is.EqualTo(0));
      Assert.That(r.Range(int.MinValue, int.MaxValue), Is.InRange(int.MinValue, int.MaxValue - 1));
    }

    [Test]
    public void RangeIsRoughlyUniform()
    {
      var r = new SimRandom(11UL).Street;
      var counts = new int[6];
      for (int i = 0; i < 60000; i++) counts[r.Range(0, 6)]++;
      foreach (int c in counts) Assert.That(c, Is.InRange(9400, 10600));
    }

    [Test]
    public void ChanceAlwaysDrawsOnce()
    {
      var a = new SimRandom(4UL).Events;
      var b = new SimRandom(4UL).Events;
      a.Chance(0f); a.Chance(1f); a.Chance(0.3f);
      b.NextUInt(); b.NextUInt(); b.NextUInt();
      Assert.That(a.NextUInt(), Is.EqualTo(b.NextUInt()));
      Assert.That(new SimRandom(4UL).Events.Chance(0f), Is.False);
      Assert.That(new SimRandom(4UL).Events.Chance(1f), Is.True);
    }

    [Test]
    public void PickWeightedRespectsZeroWeights()
    {
      var r = new SimRandom(6UL).Story;
      var w = new List<float> { 0f, 1f, 0f, 3f };
      var counts = new int[4];
      for (int i = 0; i < 4000; i++) counts[r.PickWeighted(w)]++;
      Assert.That(counts[0] + counts[2], Is.EqualTo(0));
      Assert.That(counts[3], Is.GreaterThan(counts[1] * 2));
      Assert.That(r.PickWeighted(new List<float> { 0f, -1f }), Is.EqualTo(-1));
    }

    [Test]
    public void ShuffleIsAPermutationAndDeterministic()
    {
      var a = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8 };
      var b = new List<int>(a);
      new SimRandom(10UL).World.Shuffle(a);
      new SimRandom(10UL).World.Shuffle(b);
      Assert.That(a, Is.EqualTo(b));
      Assert.That(a, Is.EquivalentTo(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }));
    }
  }
}
