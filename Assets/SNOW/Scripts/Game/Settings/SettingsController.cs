// PROTOTYPE - NOT FOR PRODUCTION
// M1-18: the player's settings at runtime. Loads settings.json (Game/Save/SaveStore + Sim/Save/SettingsFile),
// lets the settings screen read, set and step every row (SettingsRules), applies the values to the game and
// saves after each change. Rebinding is the Input System's interactive rebind on SnowInput's actions; the
// result is kept as one (action, path) override per action in SettingsData.Bindings, so it survives restart.
//
// What Apply drives:
//   SnowInput      sensitivity, aim multiplier, invert Y, hold/toggle sprint/crouch/aim, binding overrides
//   MoodDirector   ReduceFlashing (sirens hold steady, M1-21 review R1)
//   Sfx            master, music, sfx (world+player+alerts+ambience), ui, voice bus volumes
//   SnowConfig     fov, headBob, fireTrauma (camera shake) on a runtime copy of the config, so the
//                  config asset is never written and every reader of _x.C sees the player's values
//   Loc            {action:key} placeholders show the current binding
// UI scale and captions are read by the UI owners from Data.
using System;
using Snow.Game.Save;
using Snow.Sim.Save;
using Snow.Sim.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Snow.Game
{
  public enum RebindStatus { Done, Cancelled, Conflict, Failed }

  /// <summary>How a rebind ended. Conflict: Path is already used by ConflictWith; call ResolveConflict.</summary>
  public readonly struct RebindResult
  {
    public readonly string Action, Path, ConflictWith;
    public readonly RebindStatus Status;
    public RebindResult(string action, RebindStatus status, string path, string conflictWith)
    { Action = action; Status = status; Path = path; ConflictWith = conflictWith; }
  }

  public sealed class SettingsController
  {
    /// <summary>The live settings once SnowGame has booted them (null before).</summary>
    public static SettingsController Current { get; private set; }

    public SettingsData Data { get; private set; } = new SettingsData();
    /// <summary>Why the last load or save fell back or failed (null when fine).</summary>
    public string LastDetail { get; private set; }
    /// <summary>Save after every change (default). Off: call Save() yourself.</summary>
    public bool AutoSave = true;
    /// <summary>Raised after any value or binding changes (the menu can rebuild its rows).</summary>
    public event Action Changed;

    readonly string _root;
    GameContext _x;
    bool _ownConfig;
    float _baseHeadBob, _baseTrauma;

    InputActionRebindingExtensions.RebindingOperation _op;
    string _pendingAction, _pendingPath, _pendingOther, _pendingOldPath;
    readonly LocArgs _args = new LocArgs(2);

    public SettingsController(string dataRoot) { _root = dataRoot; }

    /// <summary>SnowGame hook: after Sfx and MoodDirector exist, before PlayerMotor.Init. Loads, applies, installs the key names.</summary>
    public static SettingsController Boot(GameContext x)
    {
      var s = new SettingsController(Application.persistentDataPath);
      s.Load();
      s._x = x;
      s.Apply();
      Loc.KeyNameProvider = s.KeyName;
      Current = s;
      return s;
    }

    // ---- load / save

    public void Load()
    {
      Data = SaveStore.LoadSettings(_root, out string detail) ?? new SettingsData();
      Data.Clamp();
      LastDetail = detail;
      if (detail != null && !detail.StartsWith("missing")) Debug.Log("SNOW settings: " + detail);
    }

    public bool Save()
    {
      bool ok = SaveStore.SaveSettings(_root, Data, out string err);
      LastDetail = err;
      if (!ok) Debug.LogWarning("SNOW settings: not saved (" + err + ")");
      return ok;
    }

    void Commit()
    {
      Apply();
      if (AutoSave) Save();
      Changed?.Invoke();
    }

    // ---- rows

    public float Get(SettingId id) => SettingsRules.Get(Data, id);
    public void Set(SettingId id, float value) { if (SettingsRules.Set(Data, id, value)) Commit(); }
    public void Set(SettingId id, bool on) => Set(id, on ? 1f : 0f);
    /// <summary>Left/Right on a row (see SettingsRules.Step).</summary>
    public void Step(SettingId id, int dir) { if (SettingsRules.Step(Data, id, dir)) Commit(); }

    /// <summary>The row's value as display text (localized).</summary>
    public string ValueText(SettingId id)
    {
      string vid = SettingsRules.ValueId(Data, id, out int count);
      if (vid == null) return "";
      return Loc.Format(vid, _args.Clear().Set("count", count));
    }

    /// <summary>Every row back to its default; bindings too when withBindings.</summary>
    public void ResetAll(bool withBindings)
    {
      var keep = Data.Bindings;
      Data = new SettingsData();
      if (!withBindings) Data.Bindings = keep;
      Commit();
    }

    /// <summary>All keys back to the asset defaults.</summary>
    public void ResetBindings() { Data.Bindings.Clear(); Commit(); }

    /// <summary>One key back to its asset default.</summary>
    public void ResetBinding(string action)
    {
      if (!SettingsRules.IsRebindable(action)) return;
      SettingsRules.SetOverride(Data.Bindings, action, null, null);
      Commit();
    }

    // ---- apply

    /// <summary>Pushes every value to the systems that use it. Safe to call any time.</summary>
    public void Apply()
    {
      var d = Data;
      SnowInput.Sensitivity = d.MouseSensitivity;
      SnowInput.AdsMultiplier = d.AdsMultiplier;
      SnowInput.InvertY = d.InvertY;
      if (SnowInput.HoldSprint != d.HoldSprint) SnowInput.HoldSprint = d.HoldSprint;
      if (SnowInput.HoldCrouch != d.HoldCrouch) SnowInput.HoldCrouch = d.HoldCrouch;
      if (SnowInput.HoldAim != d.HoldAim) SnowInput.HoldAim = d.HoldAim;
      ApplyBindings();
      if (_x == null) return;
      if (_x.Mood != null) _x.Mood.ReduceFlashing = d.ReduceFlashing;
      if (_x.Sfx != null)
      {
        _x.Sfx.Volume = d.MasterVolume;
        _x.Sfx.MusicVolume = d.MusicVolume;
        _x.Sfx.SfxVolume = d.SfxVolume;
        _x.Sfx.AmbienceVolume = d.SfxVolume;  // no ambience slider in M1 (SettingsData has no field)
        _x.Sfx.UiVolume = d.UiVolume;
        _x.Sfx.VoiceVolume = d.VoiceVolume;
      }
      if (_x.C != null)
      {
        if (!_ownConfig)
        {
          _baseHeadBob = _x.C.headBob; _baseTrauma = _x.C.fireTrauma;
          var copy = UnityEngine.Object.Instantiate(_x.C);
          copy.name = _x.C.name + " (settings)";
          copy.hideFlags = HideFlags.DontSave;
          _x.C = copy; _ownConfig = true;
        }
        _x.C.fov = d.Fov;
        _x.C.headBob = _baseHeadBob * d.HeadBob;
        _x.C.fireTrauma = _baseTrauma * d.CameraShake;
      }
    }

    void ApplyBindings()
    {
      if (!SnowInput.Ready) return;
      foreach (var name in SettingsRules.RebindableActions)
      {
        var a = SnowInput.Action(name);
        if (a == null || a.bindings.Count == 0) continue;
        string path = SettingsRules.OverrideFor(Data.Bindings, name);
        if (path == null) { if (!string.IsNullOrEmpty(a.bindings[0].overridePath)) a.RemoveBindingOverride(0); }
        else if (a.bindings[0].overridePath != path) a.ApplyBindingOverride(0, path);
      }
    }

    // ---- bindings

    /// <summary>Display text of the action's current key ("E", "Left Button").</summary>
    public string BindingText(string action) => SnowInput.DisplayName(action) ?? "-";

    /// <summary>Loc.KeyNameProvider: {interact:key} etc. show the bound key.</summary>
    public string KeyName(string name)
    {
      string action = SettingsRules.ActionForKeyName(name);
      return action == null ? null : SnowInput.DisplayName(action);
    }

    /// <summary>True while waiting for the player to press a key.</summary>
    public bool Rebinding => _op != null;
    /// <summary>True when the last rebind hit a key another action uses; call ResolveConflict.</summary>
    public bool HasConflict => _pendingAction != null;

    /// <summary>
    /// Waits for the next key or mouse button and binds it to the action. Escape cancels. The whole map is
    /// off while waiting. The callback gets Done (bound and saved), Cancelled, Conflict (nothing changed yet:
    /// call ResolveConflict(true) to swap the two keys, false to drop it) or Failed. False if it could not start.
    /// </summary>
    public bool Rebind(string actionId, Action<RebindResult> callback)
    {
      if (_op != null || !SettingsRules.IsRebindable(actionId)) return false;
      var a = SnowInput.Action(actionId);
      if (a == null || a.bindings.Count == 0) return false;
      _pendingAction = null;
      string before = a.bindings[0].overridePath;
      string beforeEffective = a.bindings[0].effectivePath;
      SnowInput.SetEnabled(false);
      try
      {
        _op = a.PerformInteractiveRebinding(0)
          .WithControlsExcluding("<Mouse>/delta")
          .WithControlsExcluding("<Mouse>/position")
          .WithControlsExcluding("<Mouse>/scroll")
          .WithControlsExcluding("<Pointer>/position")
          .WithControlsExcluding("<Keyboard>/anyKey")
          .WithCancelingThrough("<Keyboard>/escape")
          .OnMatchWaitForAnother(0.05f)
          .OnComplete(op => Finish(a, actionId, before, beforeEffective, false, callback))
          .OnCancel(op => Finish(a, actionId, before, beforeEffective, true, callback))
          .Start();
      }
      catch (Exception e)
      {
        Debug.LogWarning("SNOW settings: rebind " + actionId + " failed to start (" + e.Message + ")");
        _op?.Dispose(); _op = null;
        SnowInput.SetEnabled(true);
        return false;
      }
      return true;
    }

    /// <summary>Stops a running rebind (leaving the screen); the callback gets Cancelled.</summary>
    public void CancelRebind() { _op?.Cancel(); }

    void Finish(InputAction a, string actionId, string before, string beforeEffective, bool cancelled, Action<RebindResult> cb)
    {
      string chosen = a.bindings[0].effectivePath;
      _op?.Dispose(); _op = null;
      // the rebind wrote the override straight onto the action: put the old one back, then decide
      if (string.IsNullOrEmpty(before)) a.RemoveBindingOverride(0); else a.ApplyBindingOverride(0, before);
      RebindResult result;
      if (cancelled || string.IsNullOrEmpty(chosen))
        result = new RebindResult(actionId, cancelled ? RebindStatus.Cancelled : RebindStatus.Failed, null, null);
      else
      {
        string other = SettingsRules.FindConflict(actionId, chosen, SnowInput.EffectivePath);
        if (other != null)
        {
          _pendingAction = actionId; _pendingPath = chosen; _pendingOther = other; _pendingOldPath = beforeEffective;
          result = new RebindResult(actionId, RebindStatus.Conflict, chosen, other);
        }
        else
        {
          SettingsRules.SetOverride(Data.Bindings, actionId, chosen, SnowInput.DefaultPath(actionId));
          result = new RebindResult(actionId, RebindStatus.Done, chosen, null);
        }
      }
      SnowInput.SetEnabled(true);
      if (result.Status == RebindStatus.Done) Commit();
      cb?.Invoke(result);
    }

    /// <summary>After a Conflict: swap (the other action takes this action's old key) or drop the change.</summary>
    public void ResolveConflict(bool swap)
    {
      if (_pendingAction == null) return;
      if (swap)
      {
        SettingsRules.SetOverride(Data.Bindings, _pendingAction, _pendingPath, SnowInput.DefaultPath(_pendingAction));
        SettingsRules.SetOverride(Data.Bindings, _pendingOther, _pendingOldPath, SnowInput.DefaultPath(_pendingOther));
      }
      _pendingAction = _pendingPath = _pendingOther = _pendingOldPath = null;
      if (swap) Commit();
    }
  }
}
