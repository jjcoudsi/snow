// M1-17: owns the UI Toolkit views (HUD, phone, sale panel, menus, captions) and decides who draws:
// the new views or the IMGUI HudPresenter (kept as the fallback). F9 flips between them. The default is
// the new views only if the runtime PanelSettings, the USS sheets and the UIDocument came up.
// The PanelSettings and an empty ThemeStyleSheet are created in code (no hand-authored .asset while the
// editor is open); the look lives in Resources/UI/*.uss; text uses Unity's built-in runtime font.
// The views are passive: they render the M1-16 models. Until the game routes input into a UiRouter,
// MirrorLegacy keeps that router in step with today's IMGUI phone and pause scene so the views show them.
//
// Wiring (SnowGame): HudOwner.Attach(gameObject, _x);   and gate IMGUI with HudOwner.DrawImgui(scene).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Snow.Game
{
  using Snow.Sim.UI;

  public sealed class HudOwner : MonoBehaviour
  {
    public const string SheetTokens = "UI/SnowTokens", SheetHud = "UI/SnowHud", SheetOverlay = "UI/SnowOverlay", SheetMenu = "UI/SnowMenu";
    public static readonly Vector2Int ReferenceResolution = new Vector2Int(1920, 1080);

    /// <summary>The live owner (presentation only; holds no game state).</summary>
    public static HudOwner Current { get; private set; }

    /// <summary>SnowGame.OnGUI asks this before drawing the IMGUI HUD. True when there is no owner, the views
    /// are off (F9 or init failed), or the scene has no new view yet (title, summary, end screens).</summary>
    public static bool DrawImgui(SnowGame.Scene scene) => Current == null || !Current.ViewsOn || !Covers(scene) || Current.LegacyInteractive(scene);

    /// <summary>Until the game drives <see cref="Router"/> (RouterDriven), the phone and pause stay on IMGUI so
    /// they keep working with the keyboard: while either is up, IMGUI draws and the views hide.</summary>
    bool LegacyInteractive(SnowGame.Scene scene) =>
      !RouterDriven && (scene == SnowGame.Scene.Pause || (_x != null && _x.Hud != null && (_x.Hud.PhoneOpen || _x.Hud.PhoneRaise > 0.02f)));

    static bool Covers(SnowGame.Scene scene) => scene == SnowGame.Scene.Play || scene == SnowGame.Scene.Pause;

    GameContext _x;
    SnowGame _game;
    PanelSettings _panel;
    ThemeStyleSheet _theme;
    UIDocument _doc;
    VisualElement _root;
    HudView _hud;
    PhoneView _phone;
    SaleView _sale;
    MenuView _menu;
    readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();
    bool _mirrorPause;
    float _raise;

    /// <summary>The UI Toolkit panel came up; F9 can switch to it.</summary>
    public bool Ready { get; private set; }
    /// <summary>The new views draw (and IMGUI stays quiet for the scenes they cover).</summary>
    public bool ViewsOn { get; private set; }
    /// <summary>Why init failed (for the log and the dev panel), or null.</summary>
    public string InitError { get; private set; }
    /// <summary>CPU time of the last views update, milliseconds (done bar: under 1 ms).</summary>
    public double LastTickMs { get; private set; }

    /// <summary>The models the views render. The game may hand in the router it drives.</summary>
    public UiRouter Router = new UiRouter();
    /// <summary>Copy today's IMGUI phone open/close and the pause scene into <see cref="Router"/> (until the
    /// game routes input into the router itself; then set false).</summary>
    public bool MirrorLegacy = true;
    /// <summary>Set true by the game once UiRouter.Handle is called every frame and its intents are acted on.
    /// Until then the phone and pause are drawn by IMGUI (see DrawImgui) and the views show the HUD only.</summary>
    public bool RouterDriven;
    /// <summary>Caption lane (GAME_PLAN 11.2; A6): sound-designer pushes caption ids here (From = speaker id or null).</summary>
    public readonly NoteFeed Captions = new NoteFeed();
    MoodDirector _mood;
    /// <summary>Contacts app rows (name.* ids). M1's regulars plus Pike's card.</summary>
    public IReadOnlyList<string> Contacts = new[] { "brenda", "jo", "walt", "pike" };

    /// <summary>One line in SnowGame.Awake, after the controllers' Init.</summary>
    public static HudOwner Attach(GameObject host, GameContext x)
    {
      var o = host.GetComponent<HudOwner>();
      if (o == null) o = host.AddComponent<HudOwner>();
      o.Init(x);
      return o;
    }

    void Init(GameContext x)
    {
      _x = x;
      _game = GetComponent<SnowGame>();
      _mood = GetComponent<MoodDirector>();
      Current = this;
      Ready = TryBuild();
      ViewsOn = Ready;
      if (!Ready) Debug.LogWarning("SNOW: UI Toolkit views unavailable (" + InitError + "); the IMGUI HUD stays on.");
      Apply();
    }

    bool TryBuild()
    {
      try
      {
        var tokens = Resources.Load<StyleSheet>(SheetTokens);
        var hud = Resources.Load<StyleSheet>(SheetHud);
        var overlay = Resources.Load<StyleSheet>(SheetOverlay);
        var menu = Resources.Load<StyleSheet>(SheetMenu);
        if (tokens == null || hud == null || overlay == null || menu == null) { InitError = "Resources/UI/*.uss missing"; return false; }

        _panel = ScriptableObject.CreateInstance<PanelSettings>();
        _panel.name = "SnowPanel (runtime)";
        _theme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
        _theme.name = "SnowTheme (runtime)";
        _panel.themeStyleSheet = _theme;
        _panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        _panel.referenceResolution = ReferenceResolution;
        _panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        _panel.match = 1f; // match height: 21:9 widens to the corners instead of letterboxing
        _panel.sortingOrder = 10;
        _panel.clearColor = false;

        var go = new GameObject("SNOW UI");
        go.SetActive(false);
        go.transform.SetParent(transform, false);
        _doc = go.AddComponent<UIDocument>();
        _doc.panelSettings = _panel;
        go.SetActive(true);

        var docRoot = _doc.rootVisualElement;
        if (docRoot == null) { InitError = "UIDocument has no root"; return false; }
        docRoot.pickingMode = PickingMode.Ignore;
        docRoot.styleSheets.Add(tokens);
        docRoot.styleSheets.Add(hud);
        docRoot.styleSheets.Add(overlay);
        docRoot.styleSheets.Add(menu);
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null) docRoot.style.unityFontDefinition = FontDefinition.FromFont(font);

        _root = ViewKit.El(docRoot, "snow-root", "snow-root");
        _hud = new HudView(_x); _root.Add(_hud.Root);
        _phone = new PhoneView(_x); _root.Add(_phone.Root);
        _sale = new SaleView(); _root.Add(_sale.Root);
        _menu = new MenuView(); _root.Add(_menu.Root);
        _hud.Invalidate();
        return true;
      }
      catch (System.Exception e)
      {
        InitError = e.GetType().Name + ": " + e.Message;
        TearDown();
        return false;
      }
    }

    void TearDown()
    {
      if (_doc != null) Destroy(_doc.gameObject);
      if (_panel != null) Destroy(_panel);
      if (_theme != null) Destroy(_theme);
      _doc = null; _panel = null; _theme = null; _root = null;
    }

    void OnDestroy()
    {
      if (_appliedFrom != null) _appliedFrom.Changed -= OnSettingsChanged;
      if (Current == this) Current = null;
      TearDown();
    }

    // ---- game-facing API ----------------------------------------------------------------------------

    /// <summary>Shows a caption (string id) on the captions line for a few seconds.</summary>
    public void Caption(string id, string speakerId = null) => Captions.Push(id, NoteKind.Info, speakerId);

    /// <summary>A direction pip at the screen edge toward a world source (damage, gunfire, whistle, siren).</summary>
    public void Pip(PipKind kind, Vector3 source, float seconds = 2f) { if (_hud != null) _hud.Pip(kind, source, seconds); }

    /// <summary>Captions on/off and size (0 small, 1 medium, 2 large) from SettingsData.</summary>
    public void CaptionSettings(bool on, int size) { if (_hud != null) _hud.CaptionSettings(on, size); }

    /// <summary>The "Saved" disc (after a save or autosave).</summary>
    public void FlashSaved() { if (_hud != null) _hud.FlashSaved(); }

    /// <summary>The loaded caller talk-down price for the sale panel's Dialing line.</summary>
    public void SetTalkDownCost(long dollars) { if (_sale != null) _sale.TalkDownCost = dollars; }

    /// <summary>UI scale 0.8..1.5 from SettingsData.</summary>
    public void SetUiScale(float scale) { if (_panel != null) _panel.scale = Mathf.Clamp(scale, 0.8f, 1.5f); }

    int _settingsFrame = -1;

    /// <summary>The Settings screen's keys for this frame. UiDriver should call this right before UiRouter.Handle
    /// and skip Handle when it returns true (row focus, value edits, bindings page). If nobody calls it, LateUpdate
    /// does (then Q/Esc on the bindings page leaves Settings outright instead of going back one page).</summary>
    public bool HandleSettingsInput()
    {
      _settingsFrame = Time.frameCount;
      return Ready && ViewsOn && _menu != null && _menu.Settings.Handle(Router.Menus);
    }

    SettingsController _appliedFrom;
    bool _settingsDirty = true;
    void OnSettingsChanged() => _settingsDirty = true;

    /// <summary>UI scale and caption on/size from SettingsController.Current (on change only).</summary>
    void ApplySettings()
    {
      var sc = SettingsController.Current;
      if (sc != _appliedFrom)
      {
        if (_appliedFrom != null) _appliedFrom.Changed -= OnSettingsChanged;
        _appliedFrom = sc;
        if (sc != null) sc.Changed += OnSettingsChanged;
        _settingsDirty = true;
      }
      if (sc == null || !_settingsDirty) return;
      _settingsDirty = false;
      var d = sc.Data;
      SetUiScale(d.UiScale);
      CaptionSettings(d.Captions, d.CaptionSize);
    }

    /// <summary>Text tables changed (language switch): rebuild every cached label.</summary>
    public void InvalidateText()
    {
      if (!Ready) return;
      _hud.Invalidate(); _phone.Invalidate(); _sale.Invalidate(); _menu.Invalidate();
    }

    // ---- frame --------------------------------------------------------------------------------------

    void Update()
    {
      var kb = Keyboard.current;
      if (kb != null && kb.f9Key.wasPressedThisFrame && Ready)
      {
        ViewsOn = !ViewsOn;
        if (ViewsOn) InvalidateText();
        Apply();
      }
    }

    void Apply()
    {
      if (_root != null) _root.style.display = ViewsOn ? DisplayStyle.Flex : DisplayStyle.None;
    }

    // After SnowGame.Update has built this frame's HudSnapshot.
    void LateUpdate()
    {
      if (!ViewsOn || _x == null || _game == null || _x.Sim == null || _x.Sim.State == null) return;
      _watch.Restart();
      var scene = _game.scene;
      bool covered = Covers(scene) && !LegacyInteractive(scene);
      ViewKit.Show(_root, covered);
      if (!covered) { LastTickMs = 0; return; }

      float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
      var snap = _x.Hud != null ? _x.Hud.Snapshot : null;
      if (MirrorLegacy && !RouterDriven) Mirror(scene);
      Captions.Tick(dt);
      ApplySettings();
      if (_settingsFrame != Time.frameCount) HandleSettingsInput();
      var scData = SettingsController.Current != null ? SettingsController.Current.Data : null;
      bool reduceFlash = (_mood != null && _mood.ReduceFlashing) || (scData != null && scData.ReduceFlashing);
      AutoSiren(snap);

      var phoneModel = Router.Phone;
      bool phoneOpen = phoneModel.IsOpen;
      float raise = MirrorLegacy && _x.Hud != null ? _x.Hud.PhoneRaise : (_raise += ((phoneOpen ? 1f : 0f) - _raise) * (1f - Mathf.Exp(-12f * dt)));

      _hud.Tick(snap, dt, raise >= 0.5f, Captions, reduceFlash);

      var gate = snap == null || snap.SaveBlockedId == null ? SaveGateResult.Calm : SaveGateResult.No(snap.SaveBlockedId);
      var story = _x.Sim.Story;
      _phone.Tick(new PhoneFrame
      {
        Phone = phoneModel,
        Reads = MirrorLegacy && _x.Hud != null ? _x.Hud.Reads : Router.Reads,
        Inbox = story != null ? story.Inbox : null,
        Jobs = _x.Hud != null ? _x.Hud.Jobs : null,
        Contacts = Contacts,
        Hud = snap,
        Gate = gate,
        State = _x.Sim.State,
        Raise = raise,
      });
      _sale.Tick(Router.Sale);
      _menu.Tick(Router.Menus);
      _watch.Stop();
      LastTickMs = _watch.Elapsed.TotalMilliseconds;
    }

    float _sirenT;

    /// <summary>At 2+ stars, a siren pip toward the nearest chasing cop every second (the 3D siren is from 2 stars).</summary>
    void AutoSiren(HudSnapshot snap)
    {
      if (snap == null || snap.Stars < 2 || _x.Motor == null) return;
      _sirenT -= Mathf.Min(Time.unscaledDeltaTime, 0.05f);
      if (_sirenT > 0f) return;
      _sirenT = 1f;
      var eyes = snap.Eyes; var pos = _x.Motor.Pos;
      float best = float.MaxValue; Vector3 src = default; bool any = false;
      for (int i = 0; i < eyes.Count; i++)
      {
        if (eyes[i].State != EyeState.Chasing && eyes[i].State != EyeState.Lost) continue;
        var p = GameContext.ToUnity(eyes[i].Pos);
        float d = (p - pos).sqrMagnitude;
        if (d < best) { best = d; src = p; any = true; }
      }
      if (any) _hud.Pip(PipKind.Siren, src, 1.4f);
    }

    /// <summary>Today's phone and pause live in HudPresenter and SnowGame.scene; reflect them into the router.</summary>
    void Mirror(SnowGame.Scene scene)
    {
      var hud = _x.Hud;
      if (hud != null && hud.PhoneOpen != Router.Phone.IsOpen)
      {
        if (hud.PhoneOpen) { Router.Phone.Open(_x.Sim.Story.Inbox, hud.Reads); Router.Focus.Push(UiLayer.Phone); }
        else Router.ClosePhone();
      }

      bool paused = scene == SnowGame.Scene.Pause;
      if (paused && !Router.Menus.IsOpen)
      {
        Router.Menus.OpenPause();
        _mirrorPause = true;
      }
      else if (!paused && _mirrorPause)
      {
        Router.Menus.CloseAll();
        _mirrorPause = false;
      }
      if (paused)
      {
        var snap = hud != null ? hud.Snapshot : null;
        var gate = snap == null || snap.SaveBlockedId == null ? SaveGateResult.Calm : SaveGateResult.No(snap.SaveBlockedId);
        Router.Menus.Refresh(new MenuContext { Gate = gate });
      }
      Router.Sync();
    }
  }
}
