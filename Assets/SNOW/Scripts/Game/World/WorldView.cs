// PROTOTYPE - NOT FOR PRODUCTION
// W2-09: what the world looks like (from SnowGame.cs): lighting, the town, the interaction spots and
// drops with their people, customer models for open orders (driven by OrderAdded/OrderClosed events),
// bench stock, the job marker, swaying palms, the sea, the day's light and the dark "mood" shift,
// plus the music/ambience state calls (M1-19). Reads the Sim; changes nothing in it.
using System.Collections.Generic;
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Story;
  using Snow.Sim.Text;

  public sealed class WorldView
  {
    GameContext _x;
    Light _sun;
    Transform _marker;
    public readonly List<Spot> Spots = new List<Spot>();
    public readonly List<Drop> Drops = new List<Drop>();
    readonly Dictionary<int, Person> _orderModels = new Dictionary<int, Person>();
    int _benchKey = int.MinValue;

    /// <summary>How dark the world is right now (fights, searches, raids), 0..1.</summary>
    public float Intensity;

    static readonly string[] CUSTOMER_IDS = { "brenda", "lil_tony", "gus", "dr_feld", "skater_jo", "mrs_pham", "chad", "old_walt" };
    static readonly PersonLook[] CUSTOMERS = {
      new PersonLook { name = "brenda", shirt = "#ff7f6e", hat = "bun" }, new PersonLook { name = "lil_tony", shirt = "#6ec6ff", hat = "cap" },
      new PersonLook { name = "gus", shirt = "#9bd36a", big = true }, new PersonLook { name = "dr_feld", shirt = "#ffffff", hat = "shades" },
      new PersonLook { name = "skater_jo", shirt = "#ffcf4a", hat = "beanie" }, new PersonLook { name = "mrs_pham", shirt = "#c79bff", hat = "bun" },
      new PersonLook { name = "chad", shirt = "#ff9fd0", hat = "cap", hatColor = "#222222" }, new PersonLook { name = "old_walt", shirt = "#b7a58a", hat = "beanie", hatColor = "#8a4b2a" },
    };

    public void Init(GameContext ctx)
    {
      _x = ctx;
      _x.World = new GameObject("World").transform;
      SetupLighting();
      _x.Town = new Town(); _x.Town.Build(_x.World);
      _x.Dynamic = new GameObject("Dynamic").transform; _x.Dynamic.SetParent(_x.World, false);
      BuildMarker();
    }

    void SetupLighting()
    {
      var sunGo = new GameObject("Sun");
      _sun = sunGo.AddComponent<Light>();
      _sun.type = LightType.Directional; _sun.shadows = LightShadows.Soft; _sun.intensity = 1.25f; _sun.shadowStrength = 0.75f;
      _sun.color = Shapes.Hex("#fff2d6");
      sunGo.transform.rotation = Quaternion.Euler(50, -30, 0);
      RenderSettings.sun = _sun;
      RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
      RenderSettings.ambientSkyColor = Shapes.Hex("#cfe9ff");
      RenderSettings.ambientEquatorColor = Shapes.Hex("#e8dcc4");
      RenderSettings.ambientGroundColor = Shapes.Hex("#b89b72");
      RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
      RenderSettings.fogStartDistance = 80; RenderSettings.fogEndDistance = 240;
      RenderSettings.fogColor = Shapes.Hex("#bfe6ff");
      QualitySettings.shadowDistance = 80;
    }

    void BuildMarker()
    {
      _marker = new GameObject("Job Marker").transform;
      var d = Shapes.Sphere(_marker, 0.4f, "#ffe36e", Vector3.zero); d.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Unlit("#ffe36e"); d.transform.localScale = new Vector3(0.6f, 1.1f, 0.6f);
      var ring = Shapes.Cyl(_marker, 0.9f, 0.04f, "#ffe36e", new Vector3(0, -2.6f, 0)); ring.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Unlit("#ffe36e");
      foreach (var r in _marker.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ---- run setup ------------------------------------------------------------------------------

    /// <summary>New run: clears everything dynamic and rebuilds the spots and drops.</summary>
    public void ResetRun()
    {
      foreach (Transform ch in _x.Dynamic) Object.Destroy(ch.gameObject);
      _orderModels.Clear();
      _benchKey = int.MinValue;
      Intensity = 0;
      MakeSpots(); MakeDrops();
    }

    void MakeSpots()
    {
      var town = _x.Town; var dyn = _x.Dynamic;
      Spots.Clear();
      // Room 7 (M1-20 p2): built once behind the motel facade; door left open (no door prompt yet)
      if (Room7 == null) { Room7 = SnowArt.BuildMotelRoom7(town.buildings["motel"], town.buildings["motel"].root); if (Room7 != null) Room7.SetDoorOpen(true); }
      var motelBench = MakeStashSpot(StashState.MotelId, town.buildings["motel"]);
      if (Room7 != null && Room7.bench != null) { motelBench.pos = Room7.bench.position; motelBench.cans.position = Room7.bench.position + Vector3.up * 0.9f; motelBench.cans.parent.gameObject.SetActive(false); motelBench.cans.SetParent(_x.Dynamic, true); }
      Spots.Add(motelBench);
      if (Room7 != null && Room7.bed != null) Spots.Add(new Spot { id = "bed", kind = "bed", name = "", pos = Room7.bed.position, y = 0.8f });
      if (Room7 != null && Room7.wardrobe != null) Spots.Add(new Spot { id = "wardrobe", kind = "wardrobe", name = "", pos = Room7.wardrobe.position, y = 1.2f });
      // no garage spot: the garage is M2
      var marco = Person.Make(dyn, new PersonLook { name = "marco", shirt = "#e8a23c", hat = "wide", big = true, skin = "#c98e62" });
      marco.transform.position = new Vector3(120, 0.4f, Town.Shore + 3);
      var crates = new GameObject("crates").transform; crates.SetParent(dyn, false); crates.position = new Vector3(122, 0.4f, Town.Shore + 4);
      Shapes.RBox(crates, 1, 0.9f, 1, 0.1f, "#c49a62", Vector3.zero); Shapes.RBox(crates, 0.9f, 0.8f, 0.9f, 0.1f, "#b58a52", new Vector3(0.2f, 0.9f, 0.1f));
      Spots.Add(new Spot { id = "marco", kind = "supplier", name = Loc.Get("name.marco"), pos = marco.transform.position, y = 1.6f, model = marco });
      var pd = town.buildings["police"];
      var pike = Person.Make(dyn, new PersonLook { name = "pike", shirt = "#3b4f84", hat = "police", badge = true });
      pike.transform.position = pd.door + new Vector3(-3, 0, -0.5f * pd.outward);
      Spots.Add(new Spot { id = "pike", kind = "police", name = Loc.Get("name.pike"), pos = pike.transform.position, y = 1.6f, model = pike });
      float o = Town.ROAD / 2 + 1.2f;
      Spots.Add(MakeVend("v1", new Vector3(Town.RX[1] + o, 0.25f, Town.RZ[2] + o), 45));
      Spots.Add(MakeVend("v2", new Vector3(Town.RX[3] + o, 0.25f, Town.RZ[0] + o), 45));
      Spots.Add(MakeVend("v3", new Vector3(Town.RX[4] - o, 0.25f, Town.RZ[2] - o), -135));
      var dex = Person.Make(dyn, new PersonLook { name = "dex", shirt = "#7b4fd6", hat = "cap", hatColor = "#111111", backpack = true, skin = "#8d5a3b" });
      var md = town.buildings["motel"];  // D26: Dex waits in the motel lot in M1
      dex.transform.position = md.door + new Vector3(-6f, 0.25f, 4f * md.outward);
      dex.transform.rotation = Quaternion.LookRotation(new Vector3(6f, 0, -4f * md.outward));
      Spots.Add(new Spot { id = "dex", kind = "dealer", name = Loc.Get("name.dex"), pos = dex.transform.position, y = 1.6f, model = dex });
      // Lefty at the Pixel Arcade's back door (pistol and ammo, GAME_PLAN D4)
      var arc = town.buildings["arcade"];
      var lefty = Person.Make(dyn, new PersonLook { name = "Lefty", shirt = "#4a4a52", hat = "beanie", hatColor = "#1b1036", skin = "#d9a57c" });  // loc-ok: model name
      float backZ = arc.outward > 0 ? arc.footprint.yMin - 1.2f : arc.footprint.yMax + 1.2f;
      lefty.transform.position = new Vector3(arc.door.x, arc.door.y, backZ);
      LeftyDoor = SnowArt.BuildLeftyDoor(arc, dyn, lefty.transform);  // snaps Lefty behind the counter; null without the art
      if (LeftyDoor != null) LeftyDoor.SetOpen(_x.Sim.LeftyOpen);
      Spots.Add(new Spot { id = "lefty", kind = "gunshop", name = Loc.Get("name.lefty"), pos = lefty.transform.position, y = 1.6f, model = lefty });
    }

    Spot MakeStashSpot(string id, Building b)
    {
      var g = new GameObject(id + " bench").transform; g.SetParent(_x.Dynamic, false);
      g.position = b.door + new Vector3(4, 0, -1.2f * b.outward);
      Shapes.RBox(g, 2.4f, 1, 1.2f, 0.12f, "#a5713f", Vector3.zero);
      Shapes.RBox(g, 2.6f, 0.12f, 1.4f, 0.05f, "#7b4f2a", new Vector3(0, 1, 0));
      var bc = g.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.55f, 0); bc.size = new Vector3(2.6f, 1.1f, 1.4f);
      var cans = new GameObject("stock").transform; cans.SetParent(g, false); cans.localPosition = new Vector3(0, 1.12f, 0);
      return new Spot { id = id, kind = "stash", name = Loc.Get(id == StashState.MotelId ? "place.motelBench" : "place.garageBench"), pos = g.position, y = 1.1f, cans = cans };
    }

    Spot MakeVend(string id, Vector3 pos, float rot)
    {
      var m = Town.VendingMachine(_x.Dynamic); m.position = pos; m.rotation = Quaternion.Euler(0, rot, 0);
      return new Spot { id = id, kind = "vend", name = Loc.Get("place.snowcapMachine"), pos = pos, y = 1.2f };
    }

    void MakeDrops()
    {
      var town = _x.Town;
      Drops.Clear();
      // Drop id (also the building key) and its place.* string id.
      string[,] list = { { "diner", "place.diner" }, { "apts", "place.palmApts" }, { "laundro", "place.laundromat" }, { "apts2", "place.seaview" }, { "arcade", "place.arcade" }, { "shops", "place.stripMall" } };
      for (int i = 0; i < list.GetLength(0); i++) Drops.Add(new Drop { id = list[i, 0], name = Loc.Get(list[i, 1]), pos = town.buildings[list[i, 0]].door + new Vector3(-4, 0, 0) });
      Drops.Add(new Drop { id = "park", name = Loc.Get("place.fountain"), pos = new Vector3(town.park.center.x + 4, 0.35f, town.park.center.y + 4) });
      Drops.Add(new Drop { id = "beach", name = Loc.Get("place.beachHuts"), pos = new Vector3(44, 0, Town.RZ[3] + 11) });
    }

    // ---- lookups --------------------------------------------------------------------------------

    public Spot SpotById(string id) { foreach (var s in Spots) if (s.id == id) return s; return null; }
    public Drop DropById(string id) { foreach (var d in Drops) if (d.id == id) return d; return null; }
    public Vector3 SpotPos(string id) { var s = SpotById(id); return s != null ? s.pos : Vector3.zero; }
    public string DropName(string id) { var d = DropById(id); return d != null ? d.name : id; }

    /// <summary>World position and marker height for a job's TargetId (spot, stash or drop id).</summary>
    public bool TargetPos(Job j, out Vector3 pos, out float y)
    {
      pos = Vector3.zero; y = 1.5f;
      if (j == null || !j.HasTarget || j.TargetId == null) return false;
      if (j.Kind == JobKind.Order) { var d = DropById(j.TargetId); if (d == null) return false; pos = d.pos; y = 1.8f; return true; }
      var s = SpotById(j.TargetId); if (s == null) return false;
      pos = s.pos; y = s.y; return true;
    }

    /// <summary>The laundering machine nearest to p.</summary>
    public string NearestVend(Vector3 p)
    {
      Spot best = null; float bd = 1e9f;
      foreach (var s in Spots) if (s.kind == "vend") { float d = Vector3.Distance(s.pos, p); if (d < bd) { bd = d; best = s; } }
      return best != null ? best.id : null;
    }

    static PersonLook LookFor(string customerId)
    {
      for (int i = 0; i < CUSTOMER_IDS.Length; i++) if (CUSTOMER_IDS[i] == customerId) return CUSTOMERS[i];
      return CUSTOMERS[0];
    }

    // ---- order models ---------------------------------------------------------------------------

    public void OnOrderAdded(int orderId)
    {
      var o = _x.Sim.Orders.Find(orderId); if (o == null || _orderModels.ContainsKey(orderId)) return;
      var drop = DropById(o.DropId); if (drop == null) return;
      var m = Person.Make(_x.Dynamic, LookFor(o.CustomerId));
      m.transform.position = drop.pos + new Vector3(0, drop.id == "park" ? 0 : 0.25f, 0);
      _orderModels[orderId] = m;
    }

    public void OnOrderClosed(int orderId)
    {
      Person m;
      if (!_orderModels.TryGetValue(orderId, out m)) return;
      if (m != null) Object.Destroy(m.gameObject);
      _orderModels.Remove(orderId);
    }

    // ---- per frame ------------------------------------------------------------------------------

    void Face(Transform tr) { Vector3 d = _x.Motor.Pos - tr.position; d.y = 0; if (d.sqrMagnitude > 0.01f) tr.rotation = Quaternion.LookRotation(d); }

    /// <summary>Customers face you and bounce, the others (Dex too) face you (play only).</summary>
    public void AnimatePeople(float dt)
    {
      foreach (var kv in _orderModels) { if (kv.Value == null) continue; Face(kv.Value.transform); kv.Value.Bounce(_x.T + kv.Key); }
      foreach (var s in Spots) if (s.model != null && s.kind != "dealer") Face(s.model.transform);
      var dex = SpotById("dex");
      if (dex != null) { Face(dex.model.transform); dex.model.Animate(0, dt); }
    }

    /// <summary>Marker, palms, sea, sky and sun, bench stock. active = the compass job (play only).</summary>
    /// <summary>Room 7 (M1 home: bed, bench, spawn). Null when the interior art is missing.</summary>
    public SnowArt.MotelRoom Room7;
    /// <summary>Lefty's staff door; open once Lefty sells (Dex's first front repaid).</summary>
    public SnowArt.LeftyDoor LeftyDoor;

    public void Tick(Job active, bool play)
    {
      if (LeftyDoor != null && LeftyDoor.Open != _x.Sim.LeftyOpen) LeftyDoor.SetOpen(_x.Sim.LeftyOpen);
      if (play) TickShopDoor();
      float t = _x.T; var town = _x.Town;
      Vector3 tp = Vector3.zero; float ty = 0;
      bool show = play && TargetPos(active, out tp, out ty);
      _marker.gameObject.SetActive(show);
      if (show) { _marker.position = tp + Vector3.up * (ty + 2.2f + Mathf.Sin(t * 3) * 0.15f); _marker.rotation = Quaternion.Euler(0, t * 115, 0); }
      int k = 0;
      foreach (var c in town.palms) { float ph = k++ * 0.7f; c.localRotation = Quaternion.Euler(Mathf.Cos(t * 1.1f + ph) * 3, 0, Mathf.Sin(t * 1.3f + ph) * 3.5f); }
      town.water.position = new Vector3(town.water.position.x, 0.05f + Mathf.Sin(t * 0.8f) * 0.05f, town.water.position.z);
      // sun angle by hour; its colour, ambient, fog and sky belong to MoodDirector (M1-21)
      float hour = _x.Sim.HourOfDay;
      _sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(55, 20, Mathf.Clamp01((hour - 8) / 14f)), -30 + (hour - 8) * 6, 0);
      int key = BenchKey();
      if (key != _benchKey) { _benchKey = key; UpdateBenches(); }
    }

    // M1-19 cuts: Lefty's shop door. Stepping into the open doorway rings the bell, stepping back out shuts it
    // (hysteresis so standing on the line doesn't chatter). Only in play; a closed shop is silent.
    const float ShopDoorInM = 2.5f, ShopDoorOutM = 3.5f;
    bool _atShop;

    void TickShopDoor()
    {
      var d = LeftyDoor;
      bool near = false;
      if (d != null && d.Open && d.root != null && _x.Motor != null)
      {
        Vector3 dp = d.root.position - _x.Motor.Pos; dp.y = 0f;
        float r = _atShop ? ShopDoorOutM : ShopDoorInM;
        near = dp.sqrMagnitude < r * r;
      }
      if (near == _atShop) return;
      _atShop = near;
      if (d == null || d.root == null) return;
      Vector3 at = d.buzzer != null ? d.buzzer.position : d.root.position + Vector3.up * 2.2f;
      if (near) { _x.Sfx.PlayAt("shopDoorBell", at); _x.Sfx.Captions.PushAt("cap.shopDoor", at); }
      else _x.Sfx.PlayAt("shopDoorShut", d.root.position + Vector3.up * 1.2f);
    }

    /// <summary>World darkness for this frame. Music, siren and ambience belong to SfxBridge (M1-19 part 2).</summary>
    public void TickMood(float dt)
    {
      var sim = _x.Sim; var police = sim.Police;
      var raid = sim.Raids.Active;
      bool raidSoon = raid != null && sim.Clock.TotalSeconds > raid.At - GameClock.SecondsPerHour;
      bool searching = police.AnySearching || police.InStop;
      float susp = sim.Suspicion01;
      Intensity = Mathf.Max(Mathf.Max(susp * 0.6f, police.Wanted ? 1 : 0), Mathf.Max(raidSoon ? 0.75f : 0, searching ? 0.8f : 0));
    }

    int BenchKey()
    {
      int h = 17;
      var stashes = _x.Sim.State.World.Stashes;  // a List: no boxed enumerator (W2-09 review F1)
      for (int i = 0; i < stashes.Count; i++)
      {
        var st = stashes[i];
        h = h * 31 + (st.Owned ? 1 : 2);
        foreach (var c in st.LooseCans) h = h * 31 + c.Count;
        foreach (var p in st.Packs) h = (h * 31 + p.Mix) * 31 + p.Count;
        h = h * 31 + 7;
      }
      return h;
    }

    void UpdateBenches()
    {
      foreach (var s in Spots)
      {
        if (s.kind != "stash") continue;
        foreach (Transform ch in s.cans) Object.Destroy(ch.gameObject);
        var st = _x.Sim.Stash(s.id); if (st == null || !st.State.Owned) continue;
        int n = 0;
        foreach (var p in st.State.Packs)
          for (int c = 0; c < p.Count && n < 8; c++, n++)
          { var m = Town.SixPack(s.cans, p.Mix, p.ProductId); m.localPosition = new Vector3(-0.9f + (n % 4) * 0.45f, (n / 4) * 0.25f, -0.2f); }
        if (st.LooseCans > 0) Shapes.RBox(s.cans, 0.3f, 0.12f, 0.2f, 0.03f, "#f4f4f4", new Vector3(0.8f, 0, 0.25f));
      }
    }
  }
}
