using System.Collections.Generic;
using NUnit.Framework;

namespace Snow.Sim.Tests
{
  public class CharacterRigTests
  {
    [TestCase("idle.fbx", RigClip.Idle)]
    [TestCase("Idle_Pistol", RigClip.Idle)]
    [TestCase("Walk", RigClip.Walk)]
    [TestCase("walk 2.fbx", RigClip.Walk)]
    [TestCase("Run_Fast", RigClip.Run)]
    [TestCase("talk-01", RigClip.Talk)]
    [TestCase("hands_up", RigClip.HandsUp)]
    [TestCase("Hands Up.fbx", RigClip.HandsUp)]
    [TestCase("handsup", RigClip.HandsUp)]
    [TestCase("hit_reaction", RigClip.Hit)]
    [TestCase("Death_Backward", RigClip.Die)]
    [TestCase("die", RigClip.Die)]
    [TestCase("Aim.fbx", RigClip.Aim)]
    [TestCase("Assets/SNOW/Art/CharacterAnims/walk_casual.fbx", RigClip.Walk)]
    public void ClassifiesByLeadingWord(string name, RigClip expected)
    {
      Assert.That(RigClips.TryClassify(name, out var c), Is.True);
      Assert.That(c, Is.EqualTo(expected));
    }

    [TestCase("Pistol Idle")]
    [TestCase("running")]
    [TestCase("walker")]
    [TestCase("history")]
    [TestCase("")]
    [TestCase(null)]
    public void RejectsOtherNames(string name)
    {
      Assert.That(RigClips.TryClassify(name, out _), Is.False);
    }

    [Test]
    public void OnlyHitAndDieDoNotLoop()
    {
      Assert.That(RigClips.Loops(RigClip.Walk), Is.True);
      Assert.That(RigClips.Loops(RigClip.Aim), Is.True);
      Assert.That(RigClips.Loops(RigClip.Hit), Is.False);
      Assert.That(RigClips.Loops(RigClip.Die), Is.False);
    }

    [Test]
    public void LocomotionMapsWalkAndRunSpeeds()
    {
      Assert.That(RigParams.LocomotionFor(0, 1.4f, 4.5f), Is.EqualTo(0f));
      Assert.That(RigParams.LocomotionFor(0.7f, 1.4f, 4.5f), Is.EqualTo(0.5f).Within(1e-5));
      Assert.That(RigParams.LocomotionFor(1.4f, 1.4f, 4.5f), Is.EqualTo(1f).Within(1e-5));
      Assert.That(RigParams.LocomotionFor(4.5f, 1.4f, 4.5f), Is.EqualTo(2f).Within(1e-5));
      Assert.That(RigParams.LocomotionFor(99f, 1.4f, 4.5f), Is.EqualTo(2f));
      Assert.That(RigParams.LocomotionFor(-3f, 1.4f, 4.5f), Is.EqualTo(0f));
      Assert.That(RigParams.LocomotionFor(float.NaN, 1.4f, 4.5f), Is.EqualTo(0f));
      Assert.That(RigParams.LocomotionFor(1.4f, 0f, 0f), Is.EqualTo(1f).Within(1e-5), "bad reference speeds use defaults");
    }

    [Test]
    public void PosePriorityDeadThenHandsUpThenAimThenTalk()
    {
      var p = new RigPose(); p.Reset();
      p.Talking = true; p.Aiming = true; p.Speed = 2f;
      p.Resolve(1.4f, 4.5f);
      Assert.That(p.Aim, Is.True); Assert.That(p.Talk, Is.False); Assert.That(p.Locomotion, Is.GreaterThan(1f));
      p.HandsUpWish = true; p.Resolve(1.4f, 4.5f);
      Assert.That(p.HandsUp, Is.True); Assert.That(p.Aim, Is.False); Assert.That(p.Locomotion, Is.EqualTo(0f));
      p.DeadWish = true; p.Resolve(1.4f, 4.5f);
      Assert.That(p.Dead, Is.True); Assert.That(p.HandsUp, Is.False); Assert.That(p.Aim, Is.False); Assert.That(p.Talk, Is.False);
    }

    [Test]
    public void ReportsChangesOnlyWhenSomethingChanged()
    {
      var p = new RigPose(); p.Reset();
      p.Resolve(1.4f, 4.5f);
      Assert.That(p.LocomotionChanged, Is.True, "first resolve after Reset re-sends everything");
      p.Resolve(1.4f, 4.5f);
      Assert.That(p.LocomotionChanged, Is.False); Assert.That(p.FlagsChanged, Is.False);
      p.Speed = 0.01f; p.Resolve(1.4f, 4.5f);
      Assert.That(p.LocomotionChanged, Is.False, "below epsilon");
      p.Speed = 1.4f; p.Resolve(1.4f, 4.5f);
      Assert.That(p.LocomotionChanged, Is.True);
      p.Talking = true; p.Resolve(1.4f, 4.5f);
      Assert.That(p.FlagsChanged, Is.True);
      p.Resolve(1.4f, 4.5f);
      Assert.That(p.FlagsChanged, Is.False);
    }

    [Test]
    public void HitFiresOnceAndNeverWhileDead()
    {
      var p = new RigPose(); p.Reset();
      p.Hit(); p.Hit(); p.Resolve(1.4f, 4.5f);
      Assert.That(p.FireHit, Is.True);
      p.Resolve(1.4f, 4.5f);
      Assert.That(p.FireHit, Is.False);
      p.DeadWish = true; p.Hit(); p.Resolve(1.4f, 4.5f);
      Assert.That(p.FireHit, Is.False);
      p.DeadWish = false; p.Resolve(1.4f, 4.5f);
      Assert.That(p.FireHit, Is.False, "a hit taken while dead is dropped, not replayed on revive");
    }

    const string Json = @"{
      ""root"": ""Characters"", ""walkSpeed"": 1.5, ""runSpeed"": 5,
      ""civilians"": [""civ_a"", ""civ_b"", ""civ_c""],
      ""cops"": [""cop_m"", ""cop_f""],
      ""cast"": { ""Dex"": ""dex"", ""pike"": ""cop_pike"" },
      ""tints"": { ""cop"": { ""Shirt"": ""#2d3e6b"", ""bad"": ""blue"" }, ""civilian"": { ""shirt"": ""#ff7f6e"" }, ""dex"": { ""shirt"": ""#9b7bff"" } }
    }";

    [Test]
    public void CatalogParses()
    {
      var c = CharacterCatalog.Parse(Json);
      Assert.That(c.Empty, Is.False);
      Assert.That(c.WalkSpeed, Is.EqualTo(1.5f)); Assert.That(c.RunSpeed, Is.EqualTo(5f));
      Assert.That(c.Civilians, Is.EqualTo(new[] { "civ_a", "civ_b", "civ_c" }));
      Assert.That(c.Cast["dex"], Is.EqualTo("dex"));
      Assert.That(c.Tints["cop"].ContainsKey("shirt"), Is.True);
      Assert.That(c.Tints["cop"].ContainsKey("bad"), Is.False, "non-hex colours are dropped");
    }

    [Test]
    public void MissingOrBrokenCatalogIsEmpty()
    {
      Assert.That(CharacterCatalog.Parse(null).Empty, Is.True);
      Assert.That(CharacterCatalog.Parse("{ nope").Empty, Is.True);
      Assert.That(CharacterCatalog.Parse("{}").Empty, Is.True);
    }

    [Test]
    public void CandidatesFallThroughThePool()
    {
      var c = CharacterCatalog.Parse(Json); var l = new List<string>();
      c.Candidates("brenda", false, 4, l);
      Assert.That(l, Is.EqualTo(new[] { "civ_b", "civ_c", "civ_a" }));
      c.Candidates("brenda", false, -1, l);
      Assert.That(l[0], Is.EqualTo("civ_c"));
      c.Candidates("cop", true, 1, l);
      Assert.That(l, Is.EqualTo(new[] { "cop_f", "cop_m" }));
      c.Candidates("DEX", false, 0, l);
      Assert.That(l, Is.EqualTo(new[] { "dex" }), "a non-cop cast member never borrows a civilian body");
      c.Candidates("pike", true, 0, l);
      Assert.That(l, Is.EqualTo(new[] { "cop_pike", "cop_m", "cop_f" }));
      CharacterCatalog.Parse("{}").Candidates("cop", true, 0, l);
      Assert.That(l, Is.Empty);
    }

    [Test]
    public void TintsByCastThenRole()
    {
      var c = CharacterCatalog.Parse(Json);
      Assert.That(c.TintFor("dex", false)["shirt"], Is.EqualTo("#9b7bff"));
      Assert.That(c.TintFor("cop", true)["shirt"], Is.EqualTo("#2d3e6b"));
      Assert.That(c.TintFor("pike", true)["shirt"], Is.EqualTo("#2d3e6b"));
      Assert.That(c.TintFor("someone", false)["shirt"], Is.EqualTo("#ff7f6e"));
      Assert.That(CharacterCatalog.Parse("{}").TintFor("someone", false), Is.Null);
    }
  }
}
