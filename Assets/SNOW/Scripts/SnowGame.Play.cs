// PROTOTYPE - NOT FOR PRODUCTION
// SNOW in play: first-person movement with momentum, the pistol and fists, packing, orders,
// the dealer, stash heat and raids, and the police (patrol, stop and search, gunfights, backup).
using System.Collections.Generic;
using UnityEngine;

namespace Snow
{
  public partial class SnowGame
  {
    // ---- player ----
    CharacterController cc;
    Vector3 pos, vel; float yaw, pitch, crouch, bob, health, hurtT = 99, fov;
    bool onGround = true;
    int slot; int ammo; float reloadT, fireT, kick, flashT, punchT;
    Transform pistol, fists, fistR, handPack, phoneModel, brickModel, cashModel, muzzle;
    Light muzzleLight;
    Transform[] slotModels;
    const int IGNORE_RAYCAST = 2;
    int worldMask;

    void BuildPlayer()
    {
      var go = new GameObject("Player");
      go.layer = IGNORE_RAYCAST;
      cc = go.AddComponent<CharacterController>();
      cc.height = 1.8f; cc.radius = 0.38f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.4f; cc.slopeLimit = 50;
      worldMask = ~(1 << IGNORE_RAYCAST);
    }

    void PlacePlayerAtMotel()
    {
      var md = town.buildings["motel"].door;
      pos = md + new Vector3(0, 0, 3); vel = Vector3.zero; yaw = 0; pitch = 0; crouch = 0; fov = C.fov;
      cc.enabled = false; cc.transform.position = pos; cc.enabled = true;
    }

    void BuildViewModels()
    {
      viewRoot = new GameObject("View Model").transform;
      viewRoot.SetParent(cam.transform, false);
      pistol = Group("pistol");
      if (BuildArtPistol()) { } else {
      Shapes.RBox(pistol, 0.07f, 0.07f, 0.3f, 0.02f, "#2f3440", new Vector3(0, 0.0f, 0.1f), 0.6f, 0.4f);
      Shapes.RBox(pistol, 0.06f, 0.16f, 0.08f, 0.02f, "#ff8a3d", new Vector3(0, -0.15f, 0.01f)).transform.localRotation = Quaternion.Euler(-14, 0, 0);
      Shapes.Cyl(pistol, 0.018f, 0.06f, "#111111", new Vector3(0, 0.035f, 0.27f)).transform.localRotation = Quaternion.Euler(90, 0, 0);
      Shapes.RBox(pistol, 0.02f, 0.025f, 0.03f, 0.005f, "#ffe36e", new Vector3(0, 0.07f, 0.2f));
      for (int k = 0; k < 5; k++) Shapes.RBox(pistol, 0.072f, 0.012f, 0.01f, 0.004f, "#20242c", new Vector3(0, 0.06f, -0.0f - k * 0.016f));
      Shapes.Sphere(pistol, 0.06f, "#f2c49b", new Vector3(0, -0.18f, -0.03f));
      var sleeve = Shapes.Capsule(pistol, 0.06f, 0.25f, "#3d6fd6", new Vector3(0, -0.25f, -0.2f)); sleeve.transform.localRotation = Quaternion.Euler(-70, 0, 0);
      muzzle = Shapes.Sphere(pistol, 0.06f, "#ffe08a", new Vector3(0, 0.035f, 0.33f)).transform;
      muzzle.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Unlit("#ffe08a");
      }
      var ml = new GameObject("muzzle light"); ml.transform.SetParent(pistol, false); ml.transform.localPosition = new Vector3(0, 0.05f, 0.4f);
      muzzleLight = ml.AddComponent<Light>(); muzzleLight.type = LightType.Point; muzzleLight.range = 6; muzzleLight.color = Shapes.Hex("#ffcc66"); muzzleLight.intensity = 0;
      fists = Group("fists");
      Shapes.Sphere(fists, 0.075f, "#f2c49b", new Vector3(-0.18f, -0.02f, 0));
      fistR = Shapes.Sphere(fists, 0.075f, "#f2c49b", new Vector3(0.16f, 0, 0)).transform;
      handPack = Group("six-pack"); Town.SixPack(handPack, 3);
      phoneModel = Group("phone"); Shapes.RBox(phoneModel, 0.16f, 0.3f, 0.02f, 0.02f, "#111111", new Vector3(0, -0.15f, 0));
      brickModel = Group("brick"); Shapes.RBox(brickModel, 0.22f, 0.1f, 0.14f, 0.03f, "#f4f4f4", Vector3.zero);
      cashModel = Group("cash"); Shapes.RBox(cashModel, 0.18f, 0.06f, 0.09f, 0.02f, "#6fcf6f", Vector3.zero);
      slotModels = new[] { pistol, fists, brickModel, handPack, cashModel };
      BuildFlash();
      foreach (Transform t2 in viewRoot)
        foreach (var r in t2.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    Transform Group(string name)
    {
      var g = new GameObject(name).transform; g.SetParent(viewRoot, false); g.localScale = Vector3.one * 0.72f; g.gameObject.SetActive(false); return g;
    }

    void BuildMarker()
    {
      marker = new GameObject("Job Marker").transform;
      var d = Shapes.Sphere(marker, 0.4f, "#ffe36e", Vector3.zero); d.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Unlit("#ffe36e"); d.transform.localScale = new Vector3(0.6f, 1.1f, 0.6f);
      var ring = Shapes.Cyl(marker, 0.9f, 0.04f, "#ffe36e", new Vector3(0, -2.6f, 0)); ring.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Unlit("#ffe36e");
      foreach (var r in marker.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ---- collision helpers ----

    bool Blocked(Vector3 p, float r)
    {
      return Physics.CheckCapsule(p + Vector3.up * (0.3f + r), p + Vector3.up * 1.6f, r, worldMask, QueryTriggerInteraction.Ignore);
    }

    bool LineBlocked(Vector3 a, Vector3 b)
    {
      return Physics.Linecast(a + Vector3.up * 1.5f, b + Vector3.up * 1.5f, worldMask, QueryTriggerInteraction.Ignore);
    }

    // ---- the frame of play ----

    void UpdatePlay(float dt)
    {
      t += dt;
      for (int i = notes.Count - 1; i >= 0; i--) { notes[i].t -= dt; if (notes[i].t <= 0) notes.RemoveAt(i); }
      damageFlash = Mathf.Max(0, damageFlash - dt * 2); hitMark = Mathf.Max(0, hitMark - dt * 4);
      UpdateEffects(dt);

      if (searchCop != null) { searchT -= dt; if (searchT <= 0) ResolveSearch(); UpdateCops(dt); return; }

      // clock
      float hps = 14f / C.daySeconds;
      hour += dt * hps;
      if (hour >= 22) { hour = 22; EndDay(); return; }

      // phone
      if (SnowInput.Pressed(K.Tab)) { phoneOpen = !phoneOpen; if (phoneOpen) { unread = 0; sfx.Play("click"); } }
      phoneRaise += ((phoneOpen ? 1 : 0) - phoneRaise) * Mathf.Min(1, dt * 12);
      float wheel = SnowInput.Scroll();
      if (phoneOpen)
      {
        if (SnowInput.Pressed(K.Q) || SnowInput.Pressed(K.Left)) { phoneApp = (phoneApp + 3) % 4; phoneSel = 0; sfx.Play("click"); }
        if (SnowInput.Pressed(K.E) || SnowInput.Pressed(K.Right)) { phoneApp = (phoneApp + 1) % 4; phoneSel = 0; sfx.Play("click"); }
        var J = Jobs();
        if (SnowInput.Pressed(K.Up) || wheel > 0) { phoneSel = Mathf.Max(0, phoneSel - 1); sfx.Play("click"); }
        if (SnowInput.Pressed(K.Down) || wheel < 0) { phoneSel = Mathf.Min(Mathf.Max(0, J.Count - 1), phoneSel + 1); sfx.Play("click"); }
        if (phoneApp == 1 && (SnowInput.Pressed(K.Enter) || SnowInput.FirePressed()) && phoneSel < J.Count && J[phoneSel].hasTarget)
        { activeJob = J[phoneSel].id; AddNote("Job set: " + J[phoneSel].title, GOLD); sfx.Play("pop"); }
      }
      else
      {
        K[] digits = { K.D1, K.D2, K.D3, K.D4, K.D5, K.D6 };
        for (int k = 0; k < 6; k++) if (SnowInput.Pressed(digits[k])) { if (k == 5) { phoneOpen = true; unread = 0; } else slot = k; sfx.Play("click"); }
        if (wheel != 0) slot = (slot + (wheel < 0 ? 1 : 4)) % 5;
      }

      // look
      if (Cursor.lockState == CursorLockMode.Locked)
      {
        Vector2 md = SnowInput.MouseDelta();
        float sens = C.mouseSens * Mathf.Lerp(1f, 0.6f, aim);
        yaw += md.x * sens; pitch += md.y * sens; lastMouse = md;
      }
      if (!phoneOpen)
      {
        if (SnowInput.Held(K.Left)) yaw -= C.keyTurn * dt;
        if (SnowInput.Held(K.Right)) yaw += C.keyTurn * dt;
        if (SnowInput.Held(K.Up)) pitch += C.keyTurn * 0.6f * dt;
        if (SnowInput.Held(K.Down)) pitch -= C.keyTurn * 0.6f * dt;
      }
      pitch = Mathf.Clamp(pitch, -1.45f, 1.45f);

      // movement with momentum
      var target = LookTarget();
      bool packing = SnowInput.Held(K.F) && target != null && target.kind == "stash" && stash[target.id].owned;
      float ix = 0, iz = 0;
      if (SnowInput.Held(K.W)) iz += 1; if (SnowInput.Held(K.S)) iz -= 1;
      if (SnowInput.Held(K.A)) ix -= 1; if (SnowInput.Held(K.D)) ix += 1;
      bool crouching = SnowInput.Held(K.C) || SnowInput.Held(K.Ctrl);
      crouch += ((crouching ? 1 : 0) - crouch) * Mathf.Min(1, dt * 10);
      bool sprinting = SnowInput.Held(K.Shift) && iz > 0 && !crouching && !packing;
      if (aim > 0.3f) sprinting = false;
      float maxSp = (packing ? 0 : crouching ? C.crouchSpeed : sprinting ? C.sprintSpeed : C.walkSpeed) * Mathf.Lerp(1f, 0.6f, aim);
      float il = Mathf.Sqrt(ix * ix + iz * iz);
      Vector3 wish = Vector3.zero;
      if (il > 0)
      {
        ix /= il; iz /= il;
        Vector3 f = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)), r = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
        wish = (f * iz + r * ix) * maxSp;
      }
      Vector3 hv = new Vector3(vel.x, 0, vel.z);
      float acc = onGround ? C.groundAccel : C.airAccel;
      if (il > 0)
      {
        Vector3 dv = wish - hv; float m = Mathf.Min(dv.magnitude, acc * dt);
        if (dv.sqrMagnitude > 0) hv += dv.normalized * m;
      }
      else if (onGround)
      {
        float sp = hv.magnitude, drop = Mathf.Max(sp, 2) * C.friction * dt, ns = Mathf.Max(0, sp - drop);
        if (sp > 0) hv *= ns / sp;
      }
      if (SnowInput.Pressed(K.Space) && onGround && !crouching) { vel.y = C.jumpSpeed; onGround = false; }
      vel.y -= C.gravity * dt;
      vel = new Vector3(hv.x, vel.y, hv.z);
      cc.height = Mathf.Lerp(1.8f, 1.2f, crouch); cc.center = new Vector3(0, cc.height / 2, 0);
      float fallSpeed = vel.y;
      var flags = cc.Move(vel * dt);
      bool wasGround = onGround;
      onGround = (flags & CollisionFlags.Below) != 0;
      if (onGround) { if (!wasGround && fallSpeed < -6) kick += 0.02f; vel.y = -1f; }
      if ((flags & CollisionFlags.Sides) != 0) { var actual = cc.velocity; vel.x = actual.x; vel.z = actual.z; }
      pos = cc.transform.position;
      float speed = new Vector2(vel.x, vel.z).magnitude;
      if (onGround && speed > 0.5f) { float before = Mathf.Sin(bob); bob += dt * speed * 1.9f; if (before < 0 && Mathf.Sin(bob) >= 0) sfx.Play("step"); }
      fov += ((C.fov + (sprinting && speed > C.walkSpeed ? C.sprintFov : 0)) - fov) * Mathf.Min(1, dt * 6);

      // mix and packing at a bench
      if (SnowInput.Pressed(K.Z)) { mix = Mathf.Max(0, mix - 1); sfx.Play("click"); }
      if (SnowInput.Pressed(K.X)) { mix = Mathf.Min(6, mix + 1); sfx.Play("click"); }
      if (packing)
      {
        var sh = stash[target.id];
        packT += dt / C.packSecs;
        if (packT >= 1)
        {
          packT = 0;
          int avail = invCans + sh.cans;
          if (mix > avail) { AddNote(avail > 0 ? "Only " + avail + " special cans left: lower the mix (Z)." : "No special cans: buy a brick from Marco.", BAD); sfx.Play("bad"); }
          else if (!Spend(C.sodaCost)) AddNote("Not even enough for soda.", BAD);
          else
          {
            int need = mix, f = Mathf.Min(invCans, need); invCans -= f; need -= f; sh.cans -= need;
            if (invPacks.Count < C.carryPacks) invPacks.Add(mix); else sh.packs.Add(mix);
            sh.heat += C.heatPerSpecial * mix; sfx.Play("pack"); AddNote("Packed a six-pack (" + mix + " special)", Shapes.Hex("#eaf7ff"));
            if (!firstOrder) { firstOrder = true; nextOrder = 1; }
          }
        }
      }
      else packT = 0;
      if (!phoneOpen && SnowInput.Pressed(K.E) && target != null) Interact(target);

      // weapons
      fireT -= dt; kick = Mathf.Max(0, kick - dt * 0.25f); flashT -= dt; punchT = Mathf.Max(0, punchT - dt);
      if (reloadT > 0) { reloadT -= dt; if (reloadT <= 0) ammo = C.pistolMag; }
      if (SnowInput.Pressed(K.R) && slot == 0 && ammo < C.pistolMag && reloadT <= 0) { reloadT = C.reloadSecs; magDropped = false; sfx.Play("reload"); }
      if (!phoneOpen && Cursor.lockState == CursorLockMode.Locked && SnowInput.FireHeld() && fireT <= 0)
      {
        if (slot == 0)
        {
          if (reloadT > 0) { }
          else if (ammo <= 0) { if (SnowInput.FirePressed()) { sfx.Play("click"); reloadT = C.reloadSecs; magDropped = false; sfx.Play("reload"); } }
          else { Fire(); fireT = C.pistolRate; }
        }
        else if (slot == 1) { Punch(); fireT = C.punchRate; }
      }

      // orders
      nextOrder -= dt;
      if (firstOrder && nextOrder <= 0)
      {
        if (orders.Count < C.maxOrders && hour < 20.5f) MakeOrder();
        nextOrder = (C.orderGapMin + Rng() * (C.orderGapMax - C.orderGapMin)) * Mathf.Max(0.5f, 1 - rep * 0.03f);
      }
      foreach (var o in new List<Order>(orders)) if (hour >= o.due) { RemoveOrder(o); rep = Mathf.Max(0, rep - 1); Say(o.cust.name, "Forget it. Found someone else."); }

      // dealer
      var ds = SpotById("dex");
      if (dealer.hired && !dealer.jailed && dealer.stock.Count > 0)
      {
        dealer.timer += dt;
        if (dealer.timer >= C.dealerSellSecs)
        {
          dealer.timer = 0;
          int s = dealer.stock[0]; dealer.stock.RemoveAt(0);
          int val = Mathf.FloorToInt(PackValue(s) * (1 - C.dealerCut));
          bool copNear = false; foreach (var c in cops) if (c.mode != "down" && Vector3.Distance(c.pos, ds.pos) < C.copSight * 0.7f) copNear = true;
          if (copNear && Rng() < C.dealerArrest) { dealer.jailed = true; stats.seized += dealer.stock.Count + 1; dealer.stock.Clear(); Say("Dex", "Cops grabbed me on the corner. Stock is gone. Out tomorrow."); sfx.Play("bad"); }
          else { dealer.box += val; stats.sold++; stats.dealer++; }
        }
      }
      ds.model.gameObject.SetActive(!dealer.jailed);

      // stash heat and raids
      foreach (var kv in stash)
      {
        var sh = kv.Value; if (!sh.owned) continue;
        int specials = sh.cans; foreach (int p in sh.packs) specials += p;
        sh.heat += specials * C.heatStoredHour * dt * hps;
        if (sh.heat >= C.raidLine && raid == null)
        {
          raid = new Raid { stash = kv.Key, at = hour + C.raidWarning };
          Say("Pike", "Heads up: they raid the " + kv.Key + " stash at " + Fmt(raid.at) + ". Clear it out.");
          activeJob = "raid";
        }
      }
      if (raid != null)
      {
        var sp = SpotById(raid.stash);
        if (raid.squad.Count == 0 && hour >= raid.at - 0.5f)
        {
          var pd = town.buildings["police"];
          for (int k = 0; k < 3; k++) { var c = SpawnCop(pd.door + new Vector3(-2 + k * 2, 0, pd.outward)); c.mode = "raid"; c.raidTo = sp.pos + new Vector3((k - 1) * 1.5f, 0, 2); raid.squad.Add(c); }
          AddNote("Sirens: the raid team is moving.", ALERT);
        }
        if (raid.squad.Count > 0 && hour >= raid.at)
        {
          bool arrived = true; foreach (var c in raid.squad) if (c.mode == "raid" && Vector3.Distance(c.pos, c.raidTo) > 1.5f) arrived = false;
          if (arrived) ResolveRaid();
        }
      }

      // suspicion and wanted
      bool seen = AnyCopSees();
      bool closeCop = false; foreach (var c in cops) if (c.mode != "down" && c.mode != "raid" && Vector3.Distance(c.pos, pos) < C.noticeRange && CopSees(c, pos)) closeCop = true;
      if (wanted)
      {
        bool chased = false; foreach (var c in cops) if (c.mode == "hostile" && Vector3.Distance(c.pos, pos) < 40 && !LineBlocked(c.pos, pos)) chased = true;
        lostT = seen || chased ? 0 : lostT + dt;
        if (lostT >= C.loseSecs)
        {
          wanted = false; susp = 40;
          foreach (var c in cops) if (c.mode == "hostile" || c.mode == "search") { c.mode = "patrol"; c.target = NextNode(c); }
          AddNote("You lost them.", GOOD); sfx.Play("win");
        }
      }
      else
      {
        float rise = 0;
        if (closeCop && ProductOnYou()) rise += C.suspRate * (sprinting ? 1.4f : 1) * (slot == 3 || slot == 2 ? 1.5f : 1);
        if (seen && slot == 0) rise += C.suspGun;
        susp = rise > 0 ? Mathf.Min(100, susp + rise * dt) : Mathf.Max(0, susp - C.suspDecay * dt);
        bool anySearch = false; foreach (var c in cops) if (c.mode == "search") anySearch = true;
        if (susp >= 100 && !anySearch)
        {
          Cop best = null; float bd = 1e9f;
          foreach (var c in cops) if (c.mode == "patrol") { float d = Vector3.Distance(c.pos, pos); if (d < bd) { bd = d; best = c; } }
          if (best != null) { best.mode = "search"; AddNote("\"Hey! You! Stop right there!\"", ALERT); sfx.Play("bad"); }
        }
        Cop searcher = null; foreach (var c in cops) if (c.mode == "search") searcher = c;
        if (searcher != null)
        {
          float d = Vector3.Distance(searcher.pos, pos);
          if (d < 1.9f) { searchCop = searcher; searchT = 1.6f; }
          else if (!CopSees(searcher, pos) && d > 12)
          {
            searcher.lost += dt;
            if (searcher.lost > C.loseSecs) { searcher.mode = "patrol"; searcher.lost = 0; searcher.target = NextNode(searcher); susp = 50; AddNote("You slipped away.", GOOD); }
          }
          else searcher.lost = 0;
        }
      }
      // backup arrives close by when the fight thins out
      if (wanted)
      {
        backupT -= dt;
        int hostiles = 0, alive = 0; foreach (var c in cops) { if (c.mode == "hostile") hostiles++; if (c.mode != "down") alive++; }
        if (hostiles < 2 && backupT <= 0 && alive < C.copMax)
        {
          var near = new List<Vector3>(); foreach (var n in town.nodes) { float d = Vector3.Distance(n, pos); if (d > 28 && d < 50) near.Add(n); }
          var c = SpawnCop(near.Count > 0 ? Pick(near) : town.buildings["police"].door);
          c.mode = "hostile"; backupT = C.backupSecs;
          if (hostiles == 0) AddNote("Backup is closing in.", ALERT);
        }
      }

      UpdateCops(dt);

      // health
      hurtT += dt;
      if (hurtT > C.regenDelay) health = Mathf.Min(C.health, health + C.regenRate * dt);
      if (health <= 0) BlackOut();

      // mood: how dark the world should be right now
      bool raidSoon = raid != null && hour > raid.at - 1;
      bool searching = false; foreach (var c in cops) if (c.mode == "search") searching = true;
      intensity = Mathf.Max(Mathf.Max(susp / 100 * 0.6f, wanted ? 1 : 0), Mathf.Max(raidSoon ? 0.75f : 0, searching ? 0.8f : 0));
      beat += dt;
      if (intensity > 0.55f && beat > (wanted ? 0.5f : 0.8f)) { beat = 0; sfx.Play(wanted ? ((int)(t * 2) % 2 == 0 ? "sirenA" : "sirenB") : "pulse"); }
    }

    void UpdateCamera(float dt)
    {
      Vector3 feel = UpdateFeel(dt, true);
      float eye = Mathf.Lerp(C.eyeHeight, C.crouchHeight, crouch);
      float speed = new Vector2(vel.x, vel.z).magnitude, bobAmp = C.headBob * Mathf.Min(1, speed / C.sprintSpeed) * (onGround ? 1 : 0) * Mathf.Lerp(1f, 0.3f, aim);
      cam.transform.position = pos + Vector3.up * (eye + Mathf.Abs(Mathf.Sin(bob)) * bobAmp * 2 - bobAmp);
      cam.transform.rotation = Quaternion.Euler(-pitch * Mathf.Rad2Deg + feel.x, yaw * Mathf.Rad2Deg + feel.y, Mathf.Sin(bob * 0.5f) * bobAmp * 0.4f * Mathf.Rad2Deg + feel.z);
      cam.fieldOfView = fov - 18f * Smooth(aim);
      viewRoot.gameObject.SetActive(true);
      foreach (var m in slotModels) m.gameObject.SetActive(false);
      phoneModel.gameObject.SetActive(false);
      if (phoneRaise <= 0.05f)
      {
        var active = slotModels[slot];
        active.gameObject.SetActive(true);
        PoseWeapon(active, speed);
        if (active == fists) { active.localPosition = new Vector3(0, -0.2f, 0.4f) + gunPos.value; fistR.localPosition = new Vector3(0.16f, 0, punchT * 1.6f); }
        if (active == handPack || active == brickModel || active == cashModel) active.localRotation = Quaternion.Euler(-23 + swayY, 23 + swayX, 0);
      }
      bool flashing = flashT > 0 && slot == 0;
      muzzle.gameObject.SetActive(false);
      if (flash != null) flash.gameObject.SetActive(flashing);
      muzzleLight.intensity = flashing ? 8 : 0;
    }

    // ---- weapons ----

    void Fire()
    {
      ammo--; kick += C.recoil; flashT = 0.04f; sfx.Play("shot");
      float climb = Mathf.Lerp(1f, 0.5f, aim);
      pitch += C.recoil * 0.6f * climb; yaw += (Rng() - 0.5f) * C.recoil * 0.4f * climb;
      FeelOnFire();
      float spread = (C.pistolSpread + new Vector2(vel.x, vel.z).magnitude * 0.006f + (onGround ? 0 : 0.03f)) * Mathf.Lerp(1f, 0.3f, aim);
      Vector3 dir = Quaternion.Euler(-(pitch + (Rng() - 0.5f) * spread) * Mathf.Rad2Deg, (yaw + (Rng() - 0.5f) * spread) * Mathf.Rad2Deg, 0) * Vector3.forward;
      Vector3 o = cam.transform.position;
      float best = 80; Cop hitCop = null; bool head = false;
      RaycastHit hit; bool hitWorld = false;
      if (Physics.Raycast(o, dir, out hit, 80, worldMask, QueryTriggerInteraction.Ignore)) { best = hit.distance; hitWorld = true; }
      foreach (var c in cops)
      {
        if (c.mode == "down") continue;
        float tt = RayBox(o, dir, new Bounds(c.pos + Vector3.up * 1.15f, new Vector3(0.9f, 2.3f, 0.9f)));
        if (tt < best) { best = tt; hitCop = c; head = o.y + dir.y * tt > c.pos.y + 1.5f; }
      }
      Vector3 hp = o + dir * best;
      Tracer(flash != null ? flash.position : o, hp, "#ffe08a");
      if (hitCop != null) { HurtCop(hitCop, C.pistolDamage * (head ? 2 : 1), hp); FeelOnHitCop(hitCop, head, hitCop.mode == "down", dir); }
      else if (hitWorld) FeelOnHitWorld(hit);
      bool nearCop = false; foreach (var c in cops) if (c.mode != "down" && Vector3.Distance(c.pos, pos) < 30) nearCop = true;
      if (AnyCopSees() || nearCop) GoHostile();
    }

    static float RayBox(Vector3 o, Vector3 d, Bounds b)
    {
      float dist;
      return b.IntersectRay(new Ray(o, d), out dist) ? dist : float.PositiveInfinity;
    }

    void Punch()
    {
      kick += 0.02f; punchT = 0.25f; sfx.Play("punch"); camKick.velocity += new Vector3(-6f, 4f, 8f); trauma = Mathf.Min(1, trauma + 0.1f);
      Vector3 f = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
      foreach (var c in cops)
      {
        if (c.mode == "down") continue;
        Vector3 d = c.pos - pos; d.y = 0; float dist = d.magnitude;
        if (dist < 2 && Vector3.Dot(d / dist, f) > 0.6f) { HurtCop(c, C.punchDamage, c.pos + Vector3.up * 1.6f); FeelOnHitCop(c, false, c.mode == "down", f); GoHostile(); break; }
      }
    }

    void HurtCop(Cop c, float dmg, Vector3 at)
    {
      c.hp -= dmg; hitMark = 1; Puff(at, "#ff5d5d", 8, 0.07f); GoHostile();
      if (c.hp <= 0) { c.mode = "down"; c.downT = 0; AddNote("Officer down. More are coming.", ALERT); backupT = Mathf.Min(backupT, 1.5f); }
    }

    void Tracer(Vector3 a, Vector3 b, string hex)
    {
      var go = new GameObject("tracer");
      var lr = go.AddComponent<LineRenderer>();
      lr.positionCount = 2; lr.SetPosition(0, a); lr.SetPosition(1, b);
      lr.startWidth = 0.025f; lr.endWidth = 0.015f; lr.sharedMaterial = Shapes.Unlit(hex);
      lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
      effects.Add(new Effect { go = go, t = 0.08f });
    }

    void Puff(Vector3 at, string hex, int n, float size)
    {
      for (int k = 0; k < n; k++)
      {
        var s = Shapes.Sphere(null, size, hex, at);
        s.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Unlit(hex);
        effects.Add(new Effect { go = s, t = 0.35f, physics = true, vel = new Vector3((Rng() - 0.5f) * 4, Rng() * 3, (Rng() - 0.5f) * 4) });
      }
    }

    void UpdateEffects(float dt)
    {
      for (int i = effects.Count - 1; i >= 0; i--)
      {
        var e = effects[i]; e.t -= dt;
        if (e.physics && e.go != null) { e.go.transform.position += e.vel * dt; e.vel.y -= 9 * dt; e.go.transform.localScale *= 0.94f; }
        if (e.t <= 0) { if (e.go != null) Destroy(e.go); effects.RemoveAt(i); }
      }
    }

    // ---- police ----

    Vector3 NextNode(Cop c)
    {
      var opts = new List<Vector3>();
      foreach (var n in town.nodes)
      {
        float d = Vector3.Distance(n, c.pos);
        if (d > 2 && d < 47 && (Mathf.Abs(n.x - c.pos.x) < 0.5f || Mathf.Abs(n.z - c.pos.z) < 0.5f) && !LineBlocked(c.pos, n)) opts.Add(n);
      }
      return opts.Count > 0 ? Pick(opts) : Pick(town.nodes);
    }

    Cop SpawnCop(Vector3 at)
    {
      var m = Person.Make(dynamicRoot, new PersonLook { name = "cop", shirt = "#3b4f84", hat = "police", badge = true, gun = true });
      var c = new Cop { pos = new Vector3(at.x, 0, at.z), hp = C.copHealth, fireT = 1 + Rng(), flank = (Rng() - 0.5f) * 8, model = m };
      c.target = NextNode(c); cops.Add(c); return c;
    }

    void SpawnCops()
    {
      foreach (var c in cops) if (c.model != null) Destroy(c.model.gameObject);
      cops.Clear();
      int n = Mathf.Min(C.copMax, Mathf.FloorToInt(C.copsStart + (day - 1) * C.copsPerDay));
      for (int k = 0; k < n; k++) SpawnCop(town.nodes[(k * 13 + 5) % town.nodes.Count]);
    }

    bool CopSees(Cop c, Vector3 p)
    {
      Vector3 d = p - c.pos; d.y = 0; float dist = d.magnitude;
      if (dist > C.copSight) return false;
      float a = Mathf.DeltaAngle(c.yaw * Mathf.Rad2Deg, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
      if (Mathf.Abs(a) > C.copFov && dist > 3) return false;
      return !LineBlocked(c.pos, p);
    }

    bool AnyCopSees() { foreach (var c in cops) if (c.mode != "down" && c.mode != "raid" && CopSees(c, pos)) return true; return false; }

    void GoHostile()
    {
      if (!wanted) { AddNote("WANTED: the police are shooting!", ALERT); sfx.Play("bad"); }
      wanted = true; lostT = 0; searchCop = null; susp = 100;
      foreach (var c in cops) if (c.mode != "down" && c.mode != "raid" && Vector3.Distance(c.pos, pos) < 60) c.mode = "hostile";
    }

    void UpdateCops(float dt)
    {
      foreach (var c in new List<Cop>(cops))
      {
        var m = c.model; float sp = 0;
        if (c.mode == "down")
        {
          c.downT += dt;
          if (!c.tumbling) { c.fall = Mathf.Min(90, c.fall + dt * 340); m.transform.position = c.pos + Vector3.up * 0.25f; m.transform.rotation = Quaternion.Euler(-c.fall, c.yaw * Mathf.Rad2Deg, 0); }
          if (c.downT > 10) { Destroy(m.gameObject); cops.Remove(c); }
          continue;
        }
        Vector3 tgt = c.pos; float speed = C.copWalk; bool move = true;
        m.aiming = false;
        if (c.mode == "patrol") { tgt = c.target; if (Vector3.Distance(tgt, c.pos) < 0.6f) c.target = NextNode(c); }
        else if (c.mode == "search") { tgt = pos; speed = C.copRun * 0.8f; }
        else if (c.mode == "raid") { tgt = c.raidTo; speed = C.copRun * 0.7f; }
        else if (c.mode == "hostile")
        {
          float d = Vector3.Distance(pos, c.pos);
          bool sees = CopSees(c, pos) || (d < 25 && !LineBlocked(c.pos, pos));
          if (sees && d < 16)
          {
            move = false; c.yaw = Mathf.Atan2(pos.x - c.pos.x, pos.z - c.pos.z); m.aiming = true;
            c.fireT -= dt; if (c.fireT <= 0) { CopFire(c, d); c.fireT = C.copFireRate * (0.7f + Rng() * 0.6f); }
          }
          else { tgt = pos + new Vector3(c.flank, 0, -c.flank * 0.6f); speed = C.copRun; }
        }
        if (move)
        {
          Vector3 dv = tgt - c.pos; dv.y = 0; float d = dv.magnitude;
          if (d > 0.3f)
          {
            float step = Mathf.Min(d, speed * dt);
            Vector3 mx = new Vector3(dv.x / d * step, 0, 0), mz = new Vector3(0, 0, dv.z / d * step);
            if (!Blocked(c.pos + mx, 0.35f)) c.pos += mx; else if (!Blocked(c.pos + new Vector3(0, 0, Mathf.Sign(dv.z + 0.001f) * speed * dt), 0.35f)) c.pos += new Vector3(0, 0, Mathf.Sign(dv.z + 0.001f) * speed * dt);
            if (!Blocked(c.pos + mz, 0.35f)) c.pos += mz; else if (!Blocked(c.pos + new Vector3(Mathf.Sign(dv.x + 0.001f) * speed * dt, 0, 0), 0.35f)) c.pos += new Vector3(Mathf.Sign(dv.x + 0.001f) * speed * dt, 0, 0);
            c.yaw = Mathf.Atan2(dv.x, dv.z); sp = speed;
          }
        }
        c.flinch = Mathf.Max(0, c.flinch - dt * 4f);
        m.transform.position = c.pos + Vector3.up * 0.25f; m.transform.rotation = Quaternion.Euler(-c.flinch * 22f, c.yaw * Mathf.Rad2Deg, c.flinch * 8f);
        m.Animate(sp * (c.flinch > 0.3f ? 0.3f : 1f), dt);
      }
      foreach (var o in orders) { Face(o.model.transform); o.model.Bounce(t + o.id); }
      foreach (var s in spots) if (s.model != null && s.kind != "dealer") Face(s.model.transform);
      var dex = SpotById("dex"); if (dex != null) dex.model.Animate(dealer.hired ? 1.2f : 0, dt);
    }

    void Face(Transform tr) { Vector3 d = pos - tr.position; d.y = 0; if (d.sqrMagnitude > 0.01f) tr.rotation = Quaternion.LookRotation(d); }

    void CopFire(Cop c, float d)
    {
      float moving = new Vector2(vel.x, vel.z).magnitude;
      float chance = Mathf.Max(0.08f, C.copAccuracy - d * 0.012f - (moving > 5 ? 0.22f : moving > 2 ? 0.1f : 0) - crouch * 0.1f);
      sfx.Play("copShot");
      Tracer(c.pos + Vector3.up * 1.4f, pos + new Vector3((Rng() - 0.5f) * 1.5f, 1.2f, (Rng() - 0.5f) * 1.5f), "#ffe08a");
      if (Rng() < chance) { health -= C.copDamage; hurtT = 0; damageFlash = 1; sfx.Play("hurt"); kick += 0.015f; }
    }

    void ResolveSearch()
    {
      var c = searchCop; searchCop = null;
      bool found = invCans > 0;
      foreach (int s in invPacks) if (s > 0 && Rng() < s / 6f * C.searchSkill) found = true;
      c.mode = "patrol"; c.target = NextNode(c);
      if (found)
      {
        int seizedPacks = 0; foreach (int s in invPacks) if (s > 0) seizedPacks++;
        stats.seized += seizedPacks + Mathf.CeilToInt(invCans / (float)C.cansPerBrick);
        invPacks.RemoveAll(s => s > 0); invCans = 0; strikes++; susp = 0;
        AddNote("They found the special cans. Seized. Strike " + strikes + "/" + C.strikes + ".", ALERT); sfx.Play("bad");
        foreach (var sh in stash.Values) sh.heat += 15;
        if (strikes >= C.strikes) { endText = "Busted. Three strikes and Bayview PD has your name."; GoTo(Scene.Over); }
      }
      else { susp = 0; AddNote("\"Just Snowcap, officer.\" They let you go.", GOOD); sfx.Play("win"); }
    }

    void ResolveRaid()
    {
      var sh = stash[raid.stash];
      bool product = sh.cans > 0; foreach (int s in sh.packs) if (s > 0) product = true;
      foreach (var c in raid.squad) if (c.mode == "raid") { c.mode = "patrol"; c.target = NextNode(c); }
      string where = raid.stash; raid = null;
      if (product)
      {
        stats.seized += sh.packs.Count + Mathf.CeilToInt(sh.cans / (float)C.cansPerBrick);
        sh.cans = 0; sh.packs.RemoveAll(s => s > 0); sh.heat = 30; strikes++;
        Say("Scanner", "Raid at the " + where + ": product seized. Strike " + strikes + "/" + C.strikes + "."); sfx.Play("bad");
        if (strikes >= C.strikes) { endText = "Busted. The raid was the last straw."; GoTo(Scene.Over); }
      }
      else { sh.heat = 20; Say("Scanner", "Raid at the " + where + ": nothing but soda. Embarrassing for them."); sfx.Play("win"); }
    }

    void BlackOut()
    {
      float lost = Mathf.Floor(dirty * C.deathCashLoss);
      dirty -= lost; stats.seized += invPacks.Count; invPacks.Clear(); invCans = 0;
      wanted = false; susp = 0; searchCop = null;
      foreach (var c in cops) if (c.mode == "hostile" || c.mode == "search") { c.mode = "patrol"; c.target = NextNode(c); }
      PlacePlayerAtMotel(); health = C.health;
      hour = Mathf.Min(21.5f, hour + 2);
      Say("Tess", "You blacked out. I dragged you home. Your bag is empty and " + Money(lost) + " is gone.");
    }
  }
}
