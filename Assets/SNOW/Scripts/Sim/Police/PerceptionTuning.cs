// Snow.Sim police (M1-08): the M1 perception numbers (GAME_PLAN 9.1, 9.2, 5.2). Defaults equal
// police.json; FromDefs reads them through Sim/Defs (GameDefs.Data paths) so data wins at runtime.
using System;

namespace Snow.Sim.Police
{
  /// <summary>Star triggers (police.json stars.floors ids, in that order).</summary>
  public enum StarTrigger
  {
    DealSeenClose, FleeSearch, ResistSearch, PunchAnyone, HitNonCopSeen, ResistArrest,
    PistolAimedAtCop, ShotCopInSight, BulletNearCop, CopHit, OfficerDown, ShootoutLong, Star4Escalation,
  }

  /// <summary>What a cop can hear (GAME_PLAN 9.1 hearing).</summary>
  public enum SoundKind { Gunshot, Fight, Sprint }

  /// <summary>One star floor row.</summary>
  [Serializable]
  public sealed class StarFloor
  {
    public string Id;
    public int Floor;
    public bool Enabled = true;
    public string ChipKey;
  }

  /// <summary>M1 perception tuning. Plain data; one instance per rules object.</summary>
  [Serializable]
  public sealed class PerceptionTuning
  {
    // sight
    public float SightRangeM = 20f;
    public float HalfAngleDeg = 55f;
    public float NearRadiusM = 3f;
    public float EyeHeightM = 1.6f;
    public float CrouchRangeMul = 0.7f;
    /// <summary>Sight range x (1 + KnownRangeMul*K).</summary>
    public float KnownRangeMul = 0.6f;

    // awareness
    public float MeterMax = 100f;
    public float KnownFillMul = 1f;
    public float LightsOutMul = 1.5f;
    public float DecayDelaySec = 2f;
    public float DecayPerSec = 16f;
    public float RateProductInHand = 80f;
    public float RateProductConcealed = 35f;
    public float ConcealedWithinM = 11f;
    public float ConcealedKnownRangeMul = 0.6f;
    public float RatePistolInHand = 40f;
    public float RateSprinting = 15f;
    public float SprintingWithinM = 8f;
    public float RateTrespassing = 25f;
    public float DealInstant = 70f;
    public float DealMinDistFMul = 0.4f;
    public float DealStarAtDistF = 0.6f;
    public float RecognitionPerSecPerK = 30f;
    public float RecognitionCapPerK = 100f;
    public float RecognitionRangeBaseM = 6f;
    public float RecognitionRangePerKM = 14f;
    /// <summary>The only caller gain (police.awareness.callerInvestigateGain).</summary>
    public float CallerInvestigateGain = 40f;

    // stop and search
    public float SearchSec = 1.6f;
    public float FleeDistanceM = 4f;
    public float FindBase = 0.35f;
    public float FindPerSpecial = 0.1f;
    public float FindMax = 0.95f;
    public bool LooseAlwaysFound = true;
    /// <summary>Not in police.json yet (data gap): a searching cop this close starts the search.</summary>
    public float StopReachM = 1.9f;
    /// <summary>Not in police.json yet (data gap): a searching cop out of sight this long gives up.</summary>
    public float SearcherLoseSec = 6f;
    /// <summary>Not in police.json yet (data gap, M1-08 F2): sprinting only counts as fleeing this long after "Hold it".</summary>
    public float FleeGraceSec = 0.5f;

    // hearing
    public float GunshotM = 40f;
    public float FightM = 12f;
    public float SprintM = 5f;
    public float PerWallMul = 0.5f;
    public float ReactionMinSec = 0.3f;
    public float ReactionMaxSec = 0.6f;
    /// <summary>Not in police.json yet (data gap): seconds an investigating cop looks around at the spot.</summary>
    public float InvestigateLookSec = 5f;
    /// <summary>Not in police.json yet (data gap): an investigating cop this close has reached the spot.</summary>
    public float InvestigateArriveM = 1.5f;
    /// <summary>Not in police.json yet (data gap, M1-08 F3): an investigation that never reaches its spot ends after this.</summary>
    public float InvestigateMaxSec = 20f;

    // stars
    public int StarsCap = 3;
    public float AimConeDeg = 30f;
    public float BulletNearCopM = 5f;
    /// <summary>Indexed by <see cref="StarTrigger"/>.</summary>
    public StarFloor[] Floors = DefaultFloors();
    /// <summary>Responders by stars (index 0 unused).</summary>
    public int[] Responders = { 0, 2, 4, 6, 0, 0 };

    // escape (GAME_PLAN 9.3, tuned by EscapeLab M1-14)
    public float LostSightSec = 0.5f;
    public float SearchRadiusBaseM = 15f, SearchRadiusPerStarM = 10f;
    /// <summary>Hide time T by stars (index 0 unused).</summary>
    public float[] HideSec = { 0f, 10f, 18f, 28f, 40f, 60f };
    public float EscapeMulMin = 0.25f, EscapeMulMax = 3f;
    public float MulBeyondRadius = 1.5f, MulAlley = 1.5f, MulDoorHide = 1.6f, MulCrouchStill = 1.3f;
    public float MulSprinting = 0.7f, MulUnseeingCopNear = 0.5f, UnseeingCopNearM = 10f;
    public float OutfitAddFracOfT = 0.4f;
    public float ResightSeenSec = 0.5f, ResightInstantWithinM = 8f, ResightProgressMul = 0.5f;

    // known (GAME_PLAN 9.4)
    public float KnownOnClearBase = 0.3f, KnownOnClearPerPeakStar = 0.2f;
    public float KnownFadePerSec = 0.0025f;
    public float KnownOutfitMul = 0.3f;
    public bool KnownOutfitOncePerEpisode = true;
    public float KnownSleepMul = 0.5f;
    /// <summary>Snitch floor (customers.json trust snitch; Regulars sends it as Value in bp on note.snitch).</summary>
    public float KnownSnitchFloor = 0.6f;

    // Pike's filing fee (GAME_PLAN 7.2, 9.4)
    public long PikeBribeCost = 150;
    public bool PikeBribeCleanOnly = true;
    public float PikeSetsKnown = 0f;
    public int PikeRequiresStars = 0;
    public bool PikeOncePerGameDay = true;

    public float HideSecFor(int stars) => HideSec != null && stars > 0 && stars < HideSec.Length ? HideSec[stars] : 0f;
    public float SearchRadius(int stars) => SearchRadiusBaseM + SearchRadiusPerStarM * stars;

    public StarFloor FloorOf(StarTrigger t)
    {
      int i = (int)t;
      return Floors != null && i >= 0 && i < Floors.Length ? Floors[i] : null;
    }

    public int RespondersFor(int stars) => Responders != null && stars > 0 && stars < Responders.Length ? Responders[stars] : 0;

    public static readonly string[] TriggerIds =
    {
      "deal_seen_close", "flee_search", "resist_search", "punch_anyone", "hit_noncop_seen", "resist_arrest",
      "pistol_aimed_at_cop", "shot_cop_in_sight", "bullet_near_cop", "cop_hit", "officer_down", "shootout_long",
      "star4_escalation",
    };

    static StarFloor[] DefaultFloors()
    {
      int[] floor = { 1, 1, 1, 2, 2, 2, 3, 3, 3, 3, 4, 4, 5 };
      string[] chip =
      {
        "chip.dealSeen", "chip.fled", "chip.resisted", "chip.punch", "chip.hitCivilian", "chip.resistArrest",
        "chip.aimCop", "chip.shotsFired", "chip.shotsFired", "chip.copHit", null, null, null,
      };
      var a = new StarFloor[TriggerIds.Length];
      for (int i = 0; i < a.Length; i++)
        a[i] = new StarFloor { Id = TriggerIds[i], Floor = floor[i], ChipKey = chip[i], Enabled = floor[i] <= 3 };
      return a;
    }

    /// <summary>Reads police.json through the loaded defs; keys that are missing keep the defaults above.</summary>
    public static PerceptionTuning FromDefs(GameDefs defs)
    {
      var t = new PerceptionTuning();
      if (defs == null || !defs.Data.HasFile("police")) return t;
      Tuning d = defs.Data;
      float F(string path, float def) => d.Float(path, def);

      t.SightRangeM = F("police.sight.rangeM", t.SightRangeM);
      t.HalfAngleDeg = F("police.sight.halfAngleDeg", t.HalfAngleDeg);
      t.NearRadiusM = F("police.sight.nearRadiusM", t.NearRadiusM);
      t.EyeHeightM = F("police.sight.eyeHeightM", t.EyeHeightM);
      t.CrouchRangeMul = F("police.sight.crouchRangeMul", t.CrouchRangeMul);
      t.KnownRangeMul = F("police.sight.knownRangeMul", t.KnownRangeMul);

      t.MeterMax = F("police.awareness.meterMax", t.MeterMax);
      t.KnownFillMul = F("police.awareness.knownFillMul", t.KnownFillMul);
      t.LightsOutMul = F("police.awareness.lightsOutMul", t.LightsOutMul);
      t.DecayDelaySec = F("police.awareness.decayDelaySec", t.DecayDelaySec);
      t.DecayPerSec = F("police.awareness.decayPerSec", t.DecayPerSec);
      JsonNode acts = d.Get("police.awareness.acts");
      for (int i = 0; i < acts.Count; i++)
      {
        JsonNode a = acts[i];
        float rate = a["ratePerSec"].AsFloat(-1f);
        if (rate < 0f) continue;
        switch (a["id"].AsString())
        {
          case "product_in_hand": t.RateProductInHand = rate; break;
          case "product_concealed":
            t.RateProductConcealed = rate;
            t.ConcealedWithinM = a["withinM"].AsFloat(t.ConcealedWithinM);
            t.ConcealedKnownRangeMul = a["knownRangeMul"].AsFloat(t.ConcealedKnownRangeMul);
            break;
          case "pistol_in_hand": t.RatePistolInHand = rate; break;
          case "sprinting": t.RateSprinting = rate; t.SprintingWithinM = a["withinM"].AsFloat(t.SprintingWithinM); break;
          case "trespassing": t.RateTrespassing = rate; break;
        }
      }
      t.DealInstant = F("police.awareness.dealSeen.instant", t.DealInstant);
      t.DealMinDistFMul = F("police.awareness.dealSeen.minDistFMul", t.DealMinDistFMul);
      t.DealStarAtDistF = F("police.awareness.dealSeen.starAtDistF", t.DealStarAtDistF);
      t.RecognitionPerSecPerK = F("police.awareness.recognition.ratePerSecPerK", t.RecognitionPerSecPerK);
      t.RecognitionCapPerK = F("police.awareness.recognition.capPerK", t.RecognitionCapPerK);
      t.RecognitionRangeBaseM = F("police.awareness.recognition.rangeBaseM", t.RecognitionRangeBaseM);
      t.RecognitionRangePerKM = F("police.awareness.recognition.rangePerKM", t.RecognitionRangePerKM);
      t.CallerInvestigateGain = F("police.awareness.callerInvestigateGain", t.CallerInvestigateGain);

      t.SearchSec = F("police.stop.searchSec", t.SearchSec);
      t.FleeDistanceM = F("police.stop.fleeDistanceM", t.FleeDistanceM);
      t.FindBase = F("police.stop.findBase", t.FindBase);
      t.FindPerSpecial = F("police.stop.findPerSpecial", t.FindPerSpecial);
      t.FindMax = F("police.stop.findMax", t.FindMax);
      t.LooseAlwaysFound = d.Bool("police.stop.looseAlwaysFound", t.LooseAlwaysFound);
      t.StopReachM = F("police.stop.reachM", t.StopReachM);
      t.SearcherLoseSec = F("police.stop.searcherLoseSec", t.SearcherLoseSec);
      t.FleeGraceSec = F("police.stop.fleeGraceSec", t.FleeGraceSec);

      t.GunshotM = F("police.hearing.gunshotM", t.GunshotM);
      t.FightM = F("police.hearing.fightM", t.FightM);
      t.SprintM = F("police.hearing.sprintM", t.SprintM);
      t.PerWallMul = F("police.hearing.perWallMul", t.PerWallMul);
      t.ReactionMinSec = F("police.hearing.reactionMinSec", t.ReactionMinSec);
      t.ReactionMaxSec = F("police.hearing.reactionMaxSec", t.ReactionMaxSec);
      t.InvestigateLookSec = F("police.hearing.investigateLookSec", t.InvestigateLookSec);
      t.InvestigateArriveM = F("police.hearing.investigateArriveM", t.InvestigateArriveM);
      t.InvestigateMaxSec = F("police.hearing.investigateMaxSec", t.InvestigateMaxSec);

      t.StarsCap = d.Int("police.stars.capM1", t.StarsCap);
      JsonNode floors = d.Get("police.stars.floors");
      for (int i = 0; i < floors.Count; i++)
      {
        JsonNode f = floors[i];
        int k = Array.IndexOf(TriggerIds, f["id"].AsString());
        if (k < 0) continue;
        StarFloor row = t.Floors[k];
        row.Floor = f["floor"].AsInt(row.Floor);
        row.Enabled = f["enabled"].AsBool(true);
        row.ChipKey = f["chipKey"].AsString(row.ChipKey);
        if (k == (int)StarTrigger.PistolAimedAtCop) t.AimConeDeg = f["aimConeDeg"].AsFloat(t.AimConeDeg);
        if (k == (int)StarTrigger.BulletNearCop) t.BulletNearCopM = f["withinM"].AsFloat(t.BulletNearCopM);
      }
      JsonNode levels = d.Get("police.stars.levels");
      for (int i = 0; i < levels.Count; i++)
      {
        int stars = levels[i]["stars"].AsInt(0);
        if (stars > 0 && stars < t.Responders.Length) t.Responders[stars] = levels[i]["responders"].AsInt(0);
      }
      ReadEscape(d, t);
      return t;
    }

    static void ReadEscape(Tuning d, PerceptionTuning t)
    {
      t.LostSightSec = d.Float("police.escape.lostSightSec", t.LostSightSec);
      t.SearchRadiusBaseM = d.Float("police.escape.searchRadiusBaseM", t.SearchRadiusBaseM);
      t.SearchRadiusPerStarM = d.Float("police.escape.searchRadiusPerStarM", t.SearchRadiusPerStarM);
      for (int s = 1; s < t.HideSec.Length; s++)
        t.HideSec[s] = d.Float("police.escape.hideSec." + s.ToString(System.Globalization.CultureInfo.InvariantCulture), t.HideSec[s]);
      t.EscapeMulMin = d.Float("police.escape.mulMin", t.EscapeMulMin);
      t.EscapeMulMax = d.Float("police.escape.mulMax", t.EscapeMulMax);
      JsonNode mods = d.Get("police.escape.modifiers");
      for (int i = 0; i < mods.Count; i++)
      {
        JsonNode m = mods[i];
        if (!m["enabled"].AsBool(true)) continue;
        float mul = m["mul"].AsFloat(-1f);
        if (mul < 0f) continue;
        switch (m["id"].AsString())
        {
          case "beyond_search_radius": t.MulBeyondRadius = mul; break;
          case "in_alley": t.MulAlley = mul; break;
          case "door_hide_unseen": t.MulDoorHide = mul; break;
          case "crouched_still": t.MulCrouchStill = mul; break;
          case "sprinting": t.MulSprinting = mul; break;
          case "unseeing_cop_near": t.MulUnseeingCopNear = mul; t.UnseeingCopNearM = m["withinM"].AsFloat(t.UnseeingCopNearM); break;
        }
      }
      JsonNode ones = d.Get("police.escape.oneOffs");
      for (int i = 0; i < ones.Count; i++)
        if (ones[i]["id"].AsString() == "outfit_change_unseen")
          t.OutfitAddFracOfT = ones[i]["addFracOfT"].AsFloat(t.OutfitAddFracOfT);
      t.ResightSeenSec = d.Float("police.escape.resight.seenSec", t.ResightSeenSec);
      t.ResightInstantWithinM = d.Float("police.escape.resight.instantWithinM", t.ResightInstantWithinM);
      t.ResightProgressMul = d.Float("police.escape.resight.progressMul", t.ResightProgressMul);

      t.KnownOnClearBase = d.Float("police.known.onClearBase", t.KnownOnClearBase);
      t.KnownOnClearPerPeakStar = d.Float("police.known.onClearPerPeakStar", t.KnownOnClearPerPeakStar);
      t.KnownFadePerSec = d.Float("police.known.fadePerSec", t.KnownFadePerSec);
      t.KnownOutfitMul = d.Float("police.known.outfitMul", t.KnownOutfitMul);
      t.KnownOutfitOncePerEpisode = d.Bool("police.known.outfitOncePerEpisode", t.KnownOutfitOncePerEpisode);
      t.KnownSleepMul = d.Float("police.known.sleepMul", t.KnownSleepMul);
      t.KnownSnitchFloor = d.Float("customers.snitch.knownFloor", t.KnownSnitchFloor);

      t.PikeBribeCost = d.Long("police.pikeBribe.cost", t.PikeBribeCost);
      t.PikeBribeCleanOnly = d.String("police.pikeBribe.wallet", "clean") == "clean";
      t.PikeSetsKnown = d.Float("police.pikeBribe.setsKnown", t.PikeSetsKnown);
      t.PikeRequiresStars = d.Int("police.pikeBribe.requiresStars", t.PikeRequiresStars);
      t.PikeOncePerGameDay = d.Bool("police.pikeBribe.oncePerGameDay", t.PikeOncePerGameDay);
    }
  }
}
