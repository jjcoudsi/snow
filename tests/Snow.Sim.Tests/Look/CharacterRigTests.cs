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
    [TestCase("Pistol_Aim.fbx", RigClip.Aim)]
    [TestCase("Idle_Breathing", RigClip.Idle)]
    [TestCase("HandsUp.fbx", RigClip.HandsUp)]
    [TestCase("Hit_Front", RigClip.Hit)]
    [TestCase("Death_Front.fbx", RigClip.Die)]
    [TestCase("Talk_1", RigClip.Talk)]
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
    public void GarmentMeansParseLowerCaseAndDropBadHex()
    {
      var c = CharacterCatalog.Parse(@"{ ""civilians"": [""a""], ""garmentMeans"": { ""Ch33_Suit"": ""#151b30"", ""ch01_shirt"": ""grey"" } }");
      Assert.That(c.GarmentMeans["ch33_suit"], Is.EqualTo("#151b30"));
      Assert.That(c.GarmentMeans.ContainsKey("ch01_shirt"), Is.False);
    }

    [Test]
    public void MatchedTintLandsTheMeanOnTheTint()
    {
      // gamma space: plain ratio of sRGB values; mean * result == tint
      Assert.That(CharacterCatalog.MatchedTint("#808080", "#404040", false, 8f, out var r, out var g, out var b), Is.True);
      Assert.That(r, Is.EqualTo(2f).Within(1e-4f)); Assert.That(g, Is.EqualTo(2f).Within(1e-4f)); Assert.That(b, Is.EqualTo(2f).Within(1e-4f));
      // same colour: identity in both spaces
      CharacterCatalog.MatchedTint("#6b5a45", "#6b5a45", true, 8f, out r, out g, out b);
      Assert.That(r, Is.EqualTo(1f).Within(1e-3f)); Assert.That(b, Is.EqualTo(1f).Within(1e-3f));
      // a near-black garment is capped, never infinite
      CharacterCatalog.MatchedTint("#ffffff", "#000000", false, 8f, out r, out g, out b);
      Assert.That(r, Is.EqualTo(8f));
      // Joe's navy suit to Marco's brown: red gains far more than blue
      CharacterCatalog.MatchedTint("#6b5a45", "#151b30", false, 8f, out r, out g, out b);
      Assert.That(r, Is.GreaterThan(b * 2f));
      Assert.That(CharacterCatalog.MatchedTint("brown", "#151b30", false, 8f, out r, out g, out b), Is.False);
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

    [TestCase("Pistol_Idle.fbx", FpClip.Idle)]
    [TestCase("Pistol_Aim", FpClip.Aim)]
    [TestCase("Assets/SNOW/ThirdParty/Mixamo/Anims/Pistol/Pistol_Shoot.fbx", FpClip.Shoot)]
    [TestCase("pistol reload 2", FpClip.Reload)]
    [TestCase("fp_fire", FpClip.Shoot)]
    public void ClassifiesFirstPersonClips(string name, FpClip expected)
    {
      Assert.That(FpClips.TryClassify(name, out var c), Is.True);
      Assert.That(c, Is.EqualTo(expected));
    }

    [TestCase("Pistol_Walk")]
    [TestCase("Pistol_Run.fbx")]
    [TestCase("Idle")]
    [TestCase("Aim")]
    [TestCase("")]
    [TestCase(null)]
    public void FirstPersonIgnoresOtherClips(string name)
    {
      Assert.That(FpClips.TryClassify(name, out _), Is.False);
    }

    [Test]
    public void FirstPersonShootAndReloadPlayOnce()
    {
      Assert.That(FpClips.Loops(FpClip.Idle) && FpClips.Loops(FpClip.Aim), Is.True);
      Assert.That(FpClips.Loops(FpClip.Shoot) || FpClips.Loops(FpClip.Reload), Is.False);
    }

    [Test]
    public void CatalogReadsFirstPersonPosesAndSources()
    {
      var c = CharacterCatalog.Parse(@"{ ""civilians"": [""civ_a""], ""player"": ""player"", ""sources"": { ""Player"": ""Ty"", ""civ_a"": ""Kaya"" },
        ""firstPerson"": { ""eye"": [0.1, 0.2], ""recoilRot"": 7, ""hipUsesAim"": false },
        ""eyeHeight"": 1.6, ""poses"": { ""holdUpRangeM"": 8, ""holdUpConeDeg"": 90, ""copAimHoldSec"": 0.5 } }");
      Assert.That(c.Player, Is.EqualTo("player"));
      Assert.That(c.Sources["player"], Is.EqualTo("Ty"));
      Assert.That(c.FpEye, Is.EqualTo(new[] { 0.1f, 0.2f, 0.12f }), "missing entries keep their defaults");
      Assert.That(c.FpRecoilRot, Is.EqualTo(1f), "clamped");
      Assert.That(c.FpHipUsesAim, Is.False);
      Assert.That(c.EyeHeight, Is.EqualTo(1.6f));
      Assert.That(c.HoldUpRangeM, Is.EqualTo(8f)); Assert.That(c.HoldUpConeDeg, Is.EqualTo(45f), "clamped");
      Assert.That(c.CopAimHoldSec, Is.EqualTo(0.5f)); Assert.That(c.HoldUpLingerSec, Is.EqualTo(1.5f), "default");
      var d = CharacterCatalog.Parse("{}");
      Assert.That(d.Player, Is.EqualTo("")); Assert.That(d.Sources, Is.Empty);
    }

    [Test]
    public void EyeHeightSwitchesOnlyForRiggedPeople()
    {
      var c = CharacterCatalog.Parse(@"{ ""eyeHeight"": 1.6, ""crouchEyeHeight"": 1.0 }");
      Assert.That(c.EyeFor(false, false, 1.65f, 1.8f), Is.EqualTo(1.65f), "old look keeps the config value");
      Assert.That(c.EyeFor(true, false, 1.65f, 1.8f), Is.EqualTo(1.6f));
      Assert.That(c.EyeFor(true, true, 1.05f, 1.2f), Is.EqualTo(1.0f));
      Assert.That(CharacterCatalog.Parse(@"{ ""eyeHeight"": 2.5 }").EyeFor(true, false, 1.65f, 1.8f), Is.EqualTo(1.7f).Within(1e-5), "stays inside the capsule");
      Assert.That(CharacterCatalog.Parse(@"{ ""eyeHeight"": 0 }").EyeFor(true, false, 1.65f, 1.8f), Is.EqualTo(1.65f), "0 = keep config");
    }

    [Test]
    public void AimConeNeedsRangeAndAngle()
    {
      // eye at the origin looking down +z
      Assert.That(CharacterCatalog.InAimCone(0, 0, 0, 0, 0, 1, 0, 0, 10, 12, 9), Is.True);
      Assert.That(CharacterCatalog.InAimCone(0, 0, 0, 0, 0, 1, 1, 0, 10, 12, 9), Is.True, "about 5.7 degrees off");
      Assert.That(CharacterCatalog.InAimCone(0, 0, 0, 0, 0, 1, 2, 0, 10, 12, 9), Is.False, "about 11 degrees off");
      Assert.That(CharacterCatalog.InAimCone(0, 0, 0, 0, 0, 1, 0, 0, 13, 12, 9), Is.False, "out of range");
      Assert.That(CharacterCatalog.InAimCone(0, 0, 0, 0, 0, 1, 0, 0, -5, 12, 9), Is.False, "behind");
      Assert.That(CharacterCatalog.InAimCone(0, 0, 0, 0, 0, 1, 0, 0, 5, 0, 9), Is.False, "range 0 = off");
    }
  }
}
