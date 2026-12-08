// PROTOTYPE - NOT FOR PRODUCTION
// SNOW, first person, in Unity. A port of the browser prototype: walk a chunky cartoon beach
// town, buy bricks, pack Snowcap six-packs with a real/special mix, take orders on a pull-out
// phone, sell, launder, hire a dealer, and dodge or fight police before Vince's debt is due.
// This file holds the run's state, the day flow and the economy. SnowGame.Play.cs has movement,
// weapons and police; SnowGame.Hud.cs draws the HUD, the phone and the screens.
using System.Collections.Generic;
using UnityEngine;

namespace Snow
{
  public partial class SnowGame : MonoBehaviour
  {
    [Tooltip("Tuning values. Leave empty to use the defaults in SnowConfig.cs.")]
    public SnowConfig config;

    public enum Scene { Title, Play, Pause, Summary, Over, Results }
    public Scene scene = Scene.Title;

    SnowConfig C;
    Town town;
    Sfx sfx;
    Camera cam;
    Light sun;
    Transform world, dynamicRoot, viewRoot, marker;
    System.Random rand;

    // ---- run state ----
    float t, hour; int day;
    float dirty, clean; int rep, strikes, debtPaid;
    int invCans; List<int> invPacks = new List<int>();
    Dictionary<string, Stash> stash = new Dictionary<string, Stash>();
    int mix = 3; float packT;
    List<Order> orders = new List<Order>(); float nextOrder; int orderId = 1; bool firstOrder;
    List<Text> texts = new List<Text>(); int unread; List<Note> notes = new List<Note>();
    float susp; bool wanted; float lostT, backupT; float searchT; Cop searchCop;
    List<Cop> cops = new List<Cop>(); Raid raid; Dealer dealer = new Dealer();
    Dictionary<string, float> vendUsed = new Dictionary<string, float>(); bool bribed;
    bool phoneOpen; int phoneApp, phoneSel; float phoneRaise; string activeJob;
    DayStats stats = new DayStats(); DayStats summaryStats; int summaryDay; float summaryDue;
    List<Effect> effects = new List<Effect>();
    float intensity, beat, damageFlash;
    string endText = ""; int score;
    List<Spot> spots = new List<Spot>(); List<Drop> drops = new List<Drop>();

    static readonly PersonLook[] CUSTOMERS = {
      new PersonLook { name = "Brenda", shirt = "#ff7f6e", hat = "bun" }, new PersonLook { name = "Lil Tony", shirt = "#6ec6ff", hat = "cap" },
      new PersonLook { name = "Gus", shirt = "#9bd36a", big = true }, new PersonLook { name = "Dr. Feld", shirt = "#ffffff", hat = "shades" },
      new PersonLook { name = "Skater Jo", shirt = "#ffcf4a", hat = "beanie" }, new PersonLook { name = "Mrs. Pham", shirt = "#c79bff", hat = "bun" },
      new PersonLook { name = "Chad", shirt = "#ff9fd0", hat = "cap", hatColor = "#222222" }, new PersonLook { name = "Old Walt", shirt = "#b7a58a", hat = "beanie", hatColor = "#8a4b2a" },
    };

    /// <summary>Makes sure a SnowGame exists when any scene starts, so pressing Play just works.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
      if (Object.FindObjectsByType<SnowGame>().Length == 0) new GameObject("SNOW").AddComponent<SnowGame>();
    }

    void Awake()
    {
      C = config != null ? config : ScriptableObject.CreateInstance<SnowConfig>();
      Shapes.Init();
      // the scene's own camera and lights would fight ours
      foreach (var c in Object.FindObjectsByType<Camera>()) c.gameObject.SetActive(false);
      foreach (var l in Object.FindObjectsByType<Light>()) l.gameObject.SetActive(false);

      world = new GameObject("World").transform;
      SetupLighting();
      town = new Town(); town.Build(world);
      dynamicRoot = new GameObject("Dynamic").transform; dynamicRoot.SetParent(world, false);

      var camGo = new GameObject("Player Camera");
      cam = camGo.AddComponent<Camera>();
      cam.nearClipPlane = 0.03f; cam.farClipPlane = 500; cam.fieldOfView = C.fov;
      cam.clearFlags = CameraClearFlags.SolidColor;
      camGo.AddComponent<AudioListener>();
      camGo.tag = "MainCamera";
      BuildViewModels();
      BuildMarker();
      sfx = new Sfx(gameObject, C.volume);
      BuildPlayer();
      ResetRun();
      scene = Scene.Title;
      Time.timeScale = 0f;  // physics (shells, mags, bodies) only runs in Play
    }

    void OnDisable() { Time.timeScale = 1f; }

    void SetupLighting()
    {
      var sunGo = new GameObject("Sun");
      sun = sunGo.AddComponent<Light>();
      sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.intensity = 1.25f; sun.shadowStrength = 0.75f;
      sun.color = Shapes.Hex("#fff2d6");
      sunGo.transform.rotation = Quaternion.Euler(50, -30, 0);
      RenderSettings.sun = sun;
      RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
      RenderSettings.ambientSkyColor = Shapes.Hex("#cfe9ff");
      RenderSettings.ambientEquatorColor = Shapes.Hex("#e8dcc4");
      RenderSettings.ambientGroundColor = Shapes.Hex("#b89b72");
      RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
      RenderSettings.fogStartDistance = 80; RenderSettings.fogEndDistance = 240;
      RenderSettings.fogColor = Shapes.Hex("#bfe6ff");
      QualitySettings.shadowDistance = 80;
    }

    float Rng() { return (float)rand.NextDouble(); }
    T Pick<T>(IList<T> list) { return list[Mathf.Min(list.Count - 1, (int)(Rng() * list.Count))]; }

    // ---- run setup ---------------------------------------------------------------------------

    void ResetRun()
    {
      rand = new System.Random(C.seed);
      foreach (Transform ch in dynamicRoot) Destroy(ch.gameObject);
      foreach (var e in effects) if (e.go != null) Destroy(e.go);
      effects.Clear(); orders.Clear(); cops.Clear(); texts.Clear(); notes.Clear(); invPacks.Clear();
      t = 0; day = 1; hour = 8; dirty = C.startCash; clean = 0; rep = 0; strikes = 0; debtPaid = 0;
      invCans = 0; mix = 3; packT = 0; nextOrder = 4; orderId = 1; firstOrder = false; unread = 0;
      susp = 0; wanted = false; lostT = 0; backupT = 0; searchCop = null; searchT = 0; raid = null;
      dealer = new Dealer(); bribed = false; phoneOpen = false; phoneApp = 0; phoneSel = 0; phoneRaise = 0; activeJob = null;
      stats = new DayStats(); intensity = 0; damageFlash = 0; endText = ""; score = 0;
      stash.Clear(); stash["motel"] = new Stash { owned = true }; stash["garage"] = new Stash();
      vendUsed.Clear(); vendUsed["v1"] = 0; vendUsed["v2"] = 0; vendUsed["v3"] = 0;
      slot = 0; ammo = C.pistolMag; reloadT = 0; fireT = 0; shownModel = -2;
      MakeSpots(); MakeDrops();
      PlacePlayerAtMotel();
      health = C.health;
      SpawnCops();
      Say("Vince", "Your uncle Ray owed us $8,000. You inherit it. First " + Money(C.debtDay2) + " due day 2 at 10pm.");
      Say("Tess", "Cousin! Marco at the docks sells bricks. Pack them into Snowcap six-packs at the motel bench. Your jobs are in the Jobs app: the compass follows the one you pick.");
      unread = 2;
      benchKey = "";
    }

    void MakeSpots()
    {
      spots.Clear();
      spots.Add(MakeStashSpot("motel", town.buildings["motel"]));
      spots.Add(MakeStashSpot("garage", town.buildings["garage"]));
      var marco = Person.Make(dynamicRoot, new PersonLook { name = "Marco", shirt = "#e8a23c", hat = "wide", big = true, skin = "#c98e62" });
      marco.transform.position = new Vector3(120, 0.4f, Town.Shore + 3);
      var crates = new GameObject("crates").transform; crates.SetParent(dynamicRoot, false); crates.position = new Vector3(122, 0.4f, Town.Shore + 4);
      Shapes.RBox(crates, 1, 0.9f, 1, 0.1f, "#c49a62", Vector3.zero); Shapes.RBox(crates, 0.9f, 0.8f, 0.9f, 0.1f, "#b58a52", new Vector3(0.2f, 0.9f, 0.1f));
      spots.Add(new Spot { id = "marco", kind = "supplier", name = "Marco", pos = marco.transform.position, y = 1.6f, model = marco });
      var pd = town.buildings["police"];
      var pike = Person.Make(dynamicRoot, new PersonLook { name = "Pike", shirt = "#3b4f84", hat = "police", badge = true });
      pike.transform.position = pd.door + new Vector3(-3, 0, -0.5f * pd.outward);
      spots.Add(new Spot { id = "pike", kind = "police", name = "Officer Pike", pos = pike.transform.position, y = 1.6f, model = pike });
      float o = Town.ROAD / 2 + 1.2f;
      spots.Add(MakeVend("v1", new Vector3(Town.RX[1] + o, 0.25f, Town.RZ[2] + o), 45));
      spots.Add(MakeVend("v2", new Vector3(Town.RX[3] + o, 0.25f, Town.RZ[0] + o), 45));
      spots.Add(MakeVend("v3", new Vector3(Town.RX[4] - o, 0.25f, Town.RZ[2] - o), -135));
      var dex = Person.Make(dynamicRoot, new PersonLook { name = "Dex", shirt = "#7b4fd6", hat = "cap", hatColor = "#111111", backpack = true, skin = "#8d5a3b" });
      dex.transform.position = new Vector3(Town.RX[3] - Town.ROAD / 2 - 1.5f, 0.25f, Town.RZ[2] + Town.ROAD / 2 + 1.5f);
      dex.transform.rotation = Quaternion.Euler(0, -135, 0);
      spots.Add(new Spot { id = "dex", kind = "dealer", name = "Dex", pos = dex.transform.position, y = 1.6f, model = dex });
    }

    Spot MakeStashSpot(string id, Building b)
    {
      var g = new GameObject(id + " bench").transform; g.SetParent(dynamicRoot, false);
      g.position = b.door + new Vector3(4, 0, -1.2f * b.outward);
      Shapes.RBox(g, 2.4f, 1, 1.2f, 0.12f, "#a5713f", Vector3.zero);
      Shapes.RBox(g, 2.6f, 0.12f, 1.4f, 0.05f, "#7b4f2a", new Vector3(0, 1, 0));
      var bc = g.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.55f, 0); bc.size = new Vector3(2.6f, 1.1f, 1.4f);
      var cans = new GameObject("stock").transform; cans.SetParent(g, false); cans.localPosition = new Vector3(0, 1.12f, 0);
      return new Spot { id = id, kind = "stash", name = id == "motel" ? "Motel bench" : "Garage bench", pos = g.position, y = 1.1f, cans = cans };
    }

    Spot MakeVend(string id, Vector3 pos, float rot)
    {
      var m = Town.VendingMachine(dynamicRoot); m.position = pos; m.rotation = Quaternion.Euler(0, rot, 0);
      return new Spot { id = id, kind = "vend", name = "Snowcap machine", pos = pos, y = 1.2f };
    }

    void MakeDrops()
    {
      drops.Clear();
      string[,] list = { { "diner", "Mel's Diner" }, { "apts", "Palm Apartments" }, { "laundro", "Laundromat" }, { "apts2", "Seaview Flats" }, { "arcade", "Pixel Arcade" }, { "shops", "Strip Mall" } };
      for (int i = 0; i < list.GetLength(0); i++) drops.Add(new Drop { id = list[i, 0], name = list[i, 1], pos = town.buildings[list[i, 0]].door + new Vector3(-4, 0, 0) });
      drops.Add(new Drop { id = "park", name = "Park fountain", pos = new Vector3(town.park.center.x + 4, 0.35f, town.park.center.y + 4) });
      drops.Add(new Drop { id = "beach", name = "Beach huts", pos = new Vector3(44, 0, Town.RZ[3] + 11) });
    }

    // ---- helpers ------------------------------------------------------------------------------

    void Say(string from, string msg)
    {
      texts.Insert(0, new Text { from = from, msg = msg, time = Fmt(hour), day = day });
      if (texts.Count > 20) texts.RemoveAt(texts.Count - 1);
      unread++;
      AddNote(from + ": new message", Shapes.Hex("#ffe36e"));
      sfx.Play("buzz");
    }
    void AddNote(string msg, Color c) { notes.Insert(0, new Note { msg = msg, color = c, t = 3.2f }); if (notes.Count > 3) notes.RemoveAt(3); }
    void AddNote(string msg) { AddNote(msg, Color.white); }
    static readonly Color BAD = new Color(1f, 0.69f, 0.63f), GOOD = new Color(0.62f, 0.96f, 0.6f), GOLD = new Color(1f, 0.89f, 0.43f), ALERT = new Color(1f, 0.54f, 0.48f);

    public static string Fmt(float h) { int hh = Mathf.FloorToInt(h), mm = Mathf.FloorToInt((h - hh) * 60); return hh.ToString("00") + ":" + mm.ToString("00"); }
    public static string Money(float n) { return "$" + Mathf.FloorToInt(n).ToString("N0"); }
    float DebtOn(int d) { return d == 2 ? C.debtDay2 : d == 4 ? C.debtDay4 : d == 6 ? C.debtDay6 : d == 7 ? C.debtDay7 : 0; }
    float DebtTotal() { return C.debtDay2 + C.debtDay4 + C.debtDay6 + C.debtDay7; }
    bool NextDebt(int from, out int d, out float amt) { for (d = from; d <= C.days; d++) { amt = DebtOn(d); if (amt > 0) return true; } amt = 0; return false; }
    float PackValue(int s) { return C.priceBase + C.priceSpecial * s; }
    bool ProductOnYou() { if (invCans > 0) return true; foreach (int s in invPacks) if (s > 0) return true; return false; }
    bool Spend(float a) { if (dirty + clean < a) return false; float d = Mathf.Min(dirty, a); dirty -= d; clean -= a - d; stats.spent += (int)a; return true; }
    bool SpendClean(float a) { if (clean < a) return false; clean -= a; stats.spent += (int)a; return true; }
    Spot SpotById(string id) { foreach (var s in spots) if (s.id == id) return s; return null; }
    Drop DropById(string id) { foreach (var d in drops) if (d.id == id) return d; return null; }

    // ---- interaction --------------------------------------------------------------------------

    Spot LookTarget()
    {
      Vector3 fwd = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
      Spot best = null; float bestScore = 1e9f;
      var cands = new List<Spot>(spots);
      foreach (var o in orders) cands.Add(new Spot { id = o.drop.id, kind = "drop", name = o.drop.name, pos = o.drop.pos, order = o });
      foreach (var s in cands)
      {
        Vector3 d = s.pos - pos; d.y = 0; float dist = d.magnitude;
        if (dist > C.reach + 0.8f) continue;
        float dot = Vector3.Dot(d / Mathf.Max(dist, 0.001f), fwd);
        if (dot < 0.6f && dist > 1.2f) continue;
        float sc = dist * (2 - dot);
        if (sc < bestScore) { bestScore = sc; best = s; }
      }
      return best;
    }

    string Prompt(Spot s)
    {
      if (s == null) return null;
      switch (s.kind)
      {
        case "stash":
          {
            var sh = stash[s.id];
            if (!sh.owned) return "[E] Buy the garage: second stash (" + Money(C.garagePrice) + " clean)";
            bool carrying = invCans > 0 || invPacks.Count > 0, stored = sh.cans > 0 || sh.packs.Count > 0;
            return "[F] hold to pack (" + mix + " special / " + (6 - mix) + " real, Z / X)   [E] " + (carrying ? "store all" : stored ? "take stock" : "stash is empty");
          }
        case "supplier": return hour >= 20 ? "Marco: \"Closed. Come back at eight.\"" : "[E] Buy a brick  " + Money(C.brickPrice);
        case "police": return bribed ? "Pike: \"We're square for today.\"" : "[E] Bribe Pike  " + Money(C.bribePrice) + " clean";
        case "vend": return "[E] Launder  (" + Money(C.launderCap - vendUsed[s.id]) + " left today)";
        case "dealer":
          if (dealer.jailed) return "Dex is in a cell until tomorrow";
          if (!dealer.hired) return rep < C.dealerRep ? "Dex: \"Get a name first.\"  (rep " + rep + "/" + C.dealerRep + ")" : "[E] Hire Dex  " + Money(C.dealerPrice) + " clean";
          return "[E] Collect " + Money(dealer.box) + ", restock (" + dealer.stock.Count + "/" + C.dealerStock + ")";
        case "drop":
          return "[E] Hand " + s.order.cust.name + " " + s.order.packs + " pack" + (s.order.packs > 1 ? "s" : "") + " (" + s.order.min + "+ special)";
      }
      return null;
    }

    void Interact(Spot s)
    {
      switch (s.kind)
      {
        case "stash":
          {
            var sh = stash[s.id];
            if (!sh.owned)
            {
              if (SpendClean(C.garagePrice)) { sh.owned = true; AddNote("Garage bought: a second stash.", GOOD); sfx.Play("cash"); }
              else { AddNote("The garage needs clean cash: launder first.", BAD); sfx.Play("bad"); }
              return;
            }
            if (invCans > 0 || invPacks.Count > 0)
            {
              sh.cans += invCans; sh.packs.AddRange(invPacks); invCans = 0; invPacks.Clear();
              AddNote("Stored. Stock in a stash builds heat there."); sfx.Play("pop");
            }
            else
            {
              int c = Mathf.Min(sh.cans, C.carryCans); sh.cans -= c; invCans += c;
              sh.packs.Sort((a, b) => b.CompareTo(a));
              while (sh.packs.Count > 0 && invPacks.Count < C.carryPacks) { invPacks.Add(sh.packs[0]); sh.packs.RemoveAt(0); }
              sfx.Play("pop");
            }
            return;
          }
        case "supplier":
          if (hour >= 20) return;
          if (invCans + C.cansPerBrick > C.carryCans) { AddNote("Your bag is full: pack or stash first.", BAD); return; }
          if (!Spend(C.brickPrice)) { AddNote("Not enough cash for a brick.", BAD); sfx.Play("bad"); return; }
          invCans += C.cansPerBrick; AddNote("+1 brick (" + C.cansPerBrick + " special cans)", Shapes.Hex("#eaf7ff")); sfx.Play("cash");
          return;
        case "police":
          if (bribed) return;
          if (!SpendClean(C.bribePrice)) { AddNote("Pike only takes clean money.", BAD); sfx.Play("bad"); return; }
          bribed = true; foreach (var sh in stash.Values) sh.heat = Mathf.Max(0, sh.heat - C.bribeHeat);
          AddNote("Pike: \"Paperwork gets lost sometimes.\"", GOOD); sfx.Play("cash");
          return;
        case "vend":
          {
            float room = C.launderCap - vendUsed[s.id], amt = Mathf.Min(room, dirty);
            if (amt <= 0) { AddNote(room <= 0 ? "This machine is full today." : "No dirty cash to launder."); return; }
            dirty -= amt; vendUsed[s.id] += amt; float got = Mathf.Floor(amt * C.launderRate); clean += got; stats.laundered += (int)amt;
            AddNote("+" + Money(got) + " clean", GOOD); sfx.Play("cash");
            return;
          }
        case "dealer":
          {
            if (dealer.jailed) return;
            if (!dealer.hired)
            {
              if (rep < C.dealerRep) return;
              if (!SpendClean(C.dealerPrice)) { AddNote("Dex wants clean cash up front.", BAD); sfx.Play("bad"); return; }
              dealer.hired = true; Say("Dex", "Drop packs with me and I move them. Come collect. Keep cops off my corner.");
              return;
            }
            if (dealer.box > 0) { dirty += dealer.box; stats.earned += dealer.box; AddNote("+" + Money(dealer.box) + " from Dex", GOLD); dealer.box = 0; sfx.Play("cash"); }
            int gave = 0; invPacks.Sort((a, b) => b.CompareTo(a));
            for (int i = invPacks.Count - 1; i >= 0 && dealer.stock.Count < C.dealerStock; i--)
              if (invPacks[i] > 0) { dealer.stock.Add(invPacks[i]); invPacks.RemoveAt(i); gave++; }
            if (gave > 0) { AddNote("Handed Dex " + gave + " pack" + (gave > 1 ? "s" : "") + "."); if (AnyCopSees()) susp = Mathf.Min(100, susp + C.suspDeal); }
            return;
          }
        case "drop":
          {
            var o = s.order;
            var ok = new List<int>(); // indexes of packs that qualify, cheapest first
            var idx = new List<int>(); for (int i = 0; i < invPacks.Count; i++) if (invPacks[i] >= o.min) idx.Add(i);
            idx.Sort((a, b) => invPacks[a].CompareTo(invPacks[b]));
            for (int i = 0; i < idx.Count && ok.Count < o.packs; i++) ok.Add(idx[i]);
            if (ok.Count < o.packs) { AddNote(o.cust.name + " wants " + o.packs + " pack" + (o.packs > 1 ? "s" : "") + " with " + o.min + "+ special.", BAD); sfx.Play("bad"); return; }
            float pay = 0; ok.Sort((a, b) => b.CompareTo(a));
            foreach (int i in ok) { pay += PackValue(invPacks[i]); invPacks.RemoveAt(i); }
            dirty += pay; stats.sold += o.packs; stats.earned += (int)pay; rep++;
            RemoveOrder(o); AddNote("+" + Money(pay) + "  " + o.cust.name + " is happy", GOLD); sfx.Play("cash");
            if (AnyCopSees()) { susp = Mathf.Min(100, susp + C.suspDeal); AddNote("A cop saw that deal!", ALERT); }
            if (rep == C.dealerRep) Say("Tess", "People know your name now. Dex, on the corner by the Snowcap depot, might work for you.");
            return;
          }
      }
    }

    // ---- orders and jobs -----------------------------------------------------------------------

    void MakeOrder()
    {
      var free = new List<Drop>();
      foreach (var d in drops) { bool busy = false; foreach (var o in orders) if (o.drop == d) busy = true; if (!busy) free.Add(d); }
      if (free.Count == 0) return;
      var drop = Pick(free); var cust = Pick(CUSTOMERS);
      int packs = 1 + (int)(Rng() * Mathf.Min(3, 1 + rep / 5f + (day - 1) / 3f));
      int min = Mathf.Min(6, 1 + (int)(Rng() * (2 + rep / 4f)));
      var ord = new Order { id = orderId++, cust = cust, drop = drop, packs = packs, min = min, due = Mathf.Min(22, hour + C.orderHours) };
      ord.model = Person.Make(dynamicRoot, cust); ord.model.transform.position = drop.pos + new Vector3(0, drop.id == "park" ? 0 : 0.25f, 0);
      orders.Add(ord);
      if (activeJob == null || activeJob == "buy" || activeJob == "pack" || activeJob == "launder" || activeJob == "debt") activeJob = "order" + ord.id;
      Say(cust.name, packs + " pack" + (packs > 1 ? "s" : "") + ", " + min + "+ special, at " + drop.name + " by " + Fmt(ord.due) + ".");
    }

    void RemoveOrder(Order o) { orders.Remove(o); if (o.model != null) Destroy(o.model.gameObject); if (activeJob == "order" + o.id) activeJob = null; }

    List<Job> Jobs()
    {
      var J = new List<Job>();
      string sid = stash["garage"].owned && stash["garage"].heat < stash["motel"].heat ? "garage" : "motel";
      var sh = stash[sid];
      if (raid != null) { var sp = SpotById(raid.stash); J.Add(new Job { id = "raid", title = "Clear the " + raid.stash + " stash", sub = "Raid at " + Fmt(raid.at), hasTarget = true, target = sp.pos, targetY = sp.y, hot = true }); }
      foreach (var o in orders) J.Add(new Job { id = "order" + o.id, title = "Deliver to " + o.cust.name, sub = o.packs + "x pack, " + o.min + "+ special · " + o.drop.name + " · by " + Fmt(o.due), hasTarget = true, target = o.drop.pos, targetY = 1.8f });
      if (invCans == 0 && invPacks.Count == 0 && sh.cans == 0 && sh.packs.Count == 0) { var m = SpotById("marco"); J.Add(new Job { id = "buy", title = "Buy bricks from Marco", sub = "Docks · " + Money(C.brickPrice) + " each", hasTarget = true, target = m.pos, targetY = m.y }); }
      if (invCans > 0 || sh.cans > 0) { var b = SpotById(sid); J.Add(new Job { id = "pack", title = "Pack six-packs", sub = (sid == "motel" ? "Motel" : "Garage") + " bench · hold F", hasTarget = true, target = b.pos, targetY = b.y }); }
      var dx = SpotById("dex");
      if (dealer.hired && !dealer.jailed) J.Add(new Job { id = "dex", title = "Visit Dex", sub = "Holds " + dealer.stock.Count + " packs · " + Money(dealer.box) + " waiting", hasTarget = true, target = dx.pos, targetY = dx.y });
      else if (!dealer.hired && rep >= C.dealerRep) J.Add(new Job { id = "dex", title = "Hire Dex as a dealer", sub = Money(C.dealerPrice) + " clean", hasTarget = true, target = dx.pos, targetY = dx.y });
      if (dirty > 250)
      {
        Spot best = null; float bd = 1e9f;
        foreach (var s in spots) if (s.kind == "vend") { float d = Vector3.Distance(s.pos, pos); if (d < bd) { bd = d; best = s; } }
        J.Add(new Job { id = "launder", title = "Launder cash", sub = "Nearest Snowcap machine", hasTarget = true, target = best.pos, targetY = best.y });
      }
      int nd; float amt;
      if (NextDebt(day, out nd, out amt)) J.Add(new Job { id = "debt", title = nd == day ? "Have " + Money(amt) + " by 22:00" : "Pay Vince " + Money(amt) + " on day " + nd, sub = "Cash now " + Money(dirty + clean) });
      return J;
    }

    Job ActiveTarget()
    {
      var J = Jobs(); Job j = null;
      foreach (var q in J) if (q.id == activeJob && q.hasTarget) j = q;
      if (j == null) { foreach (var q in J) if (q.hasTarget) { j = q; activeJob = q.id; break; } }
      return j;
    }

    // ---- day flow ----------------------------------------------------------------------------

    void EndDay()
    {
      float due = DebtOn(day);
      summaryStats = stats; summaryDay = day; summaryDue = due;
      if (due > 0)
      {
        if (dirty + clean >= due) { Spend(due); stats.spent -= (int)due; debtPaid += (int)due; }
        else { endText = "Vince came to collect. You were " + Money(due - dirty - clean) + " short."; GoTo(Scene.Over); sfx.Play("bad"); return; }
      }
      if (day >= C.days) { endText = "Debt cleared. Bayview runs on Snowcap now."; score = (int)(dirty + clean); GoTo(Scene.Results); sfx.Play("win"); return; }
      GoTo(Scene.Summary);
    }

    void StartNextDay()
    {
      day++; hour = 8; stats = new DayStats(); bribed = false;
      vendUsed["v1"] = 0; vendUsed["v2"] = 0; vendUsed["v3"] = 0;
      foreach (var sh in stash.Values) sh.heat = Mathf.Max(0, sh.heat - C.heatNightDecay);
      foreach (var o in new List<Order>(orders)) RemoveOrder(o);
      nextOrder = 3; susp = 0; wanted = false; searchCop = null; dealer.jailed = false; raid = null;
      PlacePlayerAtMotel(); health = C.health;
      SpawnCops();
      int nd; float amt;
      if (NextDebt(day, out nd, out amt)) Say("Vince", nd == day ? Money(amt) + " tonight at 10. Don't be short." : "Next " + Money(amt) + " on day " + nd + ".");
      if (day == 3) Say("Tess", "Keeping all the product in one stash draws heat. The garage would spread it out. Laundered cash buys it.");
    }

    void GoTo(Scene s)
    {
      scene = s;
      bool locked = s == Scene.Play;
      Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
      Cursor.visible = !locked;
      Time.timeScale = locked ? 1f : 0f;
    }

    // ---- frame ----------------------------------------------------------------------------

    // clicking back into the window (or the editor's Game view) must not also fire
    void OnApplicationFocus(bool focused) { if (focused) lockClick = true; }

    void Update()
    {
      // unscaled so the title and summary cameras keep moving while timeScale is 0; clamped against hitches
      float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
      // the click that captured the cursor (or focused the window) stays swallowed until it is released
      if (lockClick && !SnowInput.FireHeld()) lockClick = false;
      if (SnowInput.Pressed(K.M)) sfx.muted = !sfx.muted;
      switch (scene)
      {
        case Scene.Title:
          t += dt; OrbitCamera();
          if (SnowInput.Pressed(K.Enter) || SnowInput.Pressed(K.Space)) { ResetRun(); GoTo(Scene.Play); }
          break;
        case Scene.Play:
          if (SnowInput.Pressed(K.P) || SnowInput.Pressed(K.Escape)) { GoTo(Scene.Pause); break; }
          // the click that captures the cursor is swallowed so it doesn't fire
          if (Cursor.lockState != CursorLockMode.Locked && SnowInput.FirePressed()) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; lockClick = true; }
          UpdatePlay(dt);
          UpdateCamera(dt);
          break;
        case Scene.Pause:
          if (SnowInput.Pressed(K.P) || SnowInput.Pressed(K.Escape)) GoTo(Scene.Play);
          break;
        case Scene.Summary:
          t += dt; OrbitCamera();
          if (SnowInput.Pressed(K.Enter) || SnowInput.Pressed(K.Space)) { StartNextDay(); GoTo(Scene.Play); }
          break;
        case Scene.Over:
          if (SnowInput.Pressed(K.R) || SnowInput.Pressed(K.Enter)) { ResetRun(); GoTo(Scene.Play); }
          break;
        case Scene.Results:
          if (SnowInput.Pressed(K.Enter)) { ResetRun(); GoTo(Scene.Play); }
          break;
      }
      UpdateWorldVisuals(dt);
    }

    void OrbitCamera()
    {
      cam.transform.position = new Vector3(92 + Mathf.Cos(t * 0.05f) * 70, 38, 60 + Mathf.Sin(t * 0.05f) * 70);
      cam.transform.LookAt(new Vector3(92, 0, 60));
      cam.fieldOfView = 55;
      viewRoot.gameObject.SetActive(false);
    }

    string benchKey = "";
    void UpdateWorldVisuals(float dt)
    {
      // marker over the active job
      var j = scene == Scene.Play ? ActiveTarget() : null;
      marker.gameObject.SetActive(j != null);
      if (j != null) { marker.position = j.target + Vector3.up * (j.targetY + 2.2f + Mathf.Sin(t * 3) * 0.15f); marker.rotation = Quaternion.Euler(0, t * 115, 0); }
      // palms sway, the sea bobs
      int k = 0;
      foreach (var c in town.palms) { float ph = k++ * 0.7f; c.localRotation = Quaternion.Euler(Mathf.Cos(t * 1.1f + ph) * 3, 0, Mathf.Sin(t * 1.3f + ph) * 3.5f); }
      town.water.position = new Vector3(town.water.position.x, 0.05f + Mathf.Sin(t * 0.8f) * 0.05f, town.water.position.z);
      // the day goes by: sun lowers and warms, sky dims after 17:00
      float dusk = Mathf.Clamp01((hour - 17) / 5f);
      Color sky = new Color(0.56f - 0.2f * dusk, 0.83f - 0.4f * dusk, 1f - 0.45f * dusk);
      // the dark shift: fights and raids drain the colour out of the world
      float I = intensity;
      Color grey = new Color(0.35f, 0.37f, 0.42f);
      cam.backgroundColor = Color.Lerp(sky, grey, I * 0.7f);
      RenderSettings.fogColor = cam.backgroundColor;
      sun.color = Color.Lerp(new Color(1, 0.95f - 0.25f * dusk, 0.84f - 0.4f * dusk), new Color(0.75f, 0.78f, 0.9f), I * 0.8f);
      sun.intensity = Mathf.Lerp(1.25f - 0.45f * dusk, 0.7f, I);
      sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(55, 20, Mathf.Clamp01((hour - 8) / 14f)), -30 + (hour - 8) * 6, 0);
      RenderSettings.ambientSkyColor = Color.Lerp(Shapes.Hex("#cfe9ff"), grey, I * 0.6f);
      RenderSettings.ambientEquatorColor = Color.Lerp(Shapes.Hex("#e8dcc4"), grey, I * 0.6f);
      // bench stock follows what is stored
      string key = "";
      foreach (var id in new[] { "motel", "garage" }) { var sh = stash[id]; key += id + sh.owned + sh.cans + ":" + string.Join(",", sh.packs.ConvertAll(x => x.ToString()).ToArray()) + "|"; }
      if (key != benchKey) { benchKey = key; UpdateBenches(); }
    }

    void UpdateBenches()
    {
      foreach (var s in spots)
      {
        if (s.kind != "stash") continue;
        foreach (Transform ch in s.cans) Destroy(ch.gameObject);
        var sh = stash[s.id];
        if (!sh.owned) continue;
        int n = Mathf.Min(8, sh.packs.Count);
        for (int k = 0; k < n; k++) { var m = Town.SixPack(s.cans, sh.packs[k]); m.localPosition = new Vector3(-0.9f + (k % 4) * 0.45f, (k / 4) * 0.25f, -0.2f); }
        if (sh.cans > 0) Shapes.RBox(s.cans, 0.3f, 0.12f, 0.2f, 0.03f, "#f4f4f4", new Vector3(0.8f, 0, 0.25f));
      }
    }
  }
}
