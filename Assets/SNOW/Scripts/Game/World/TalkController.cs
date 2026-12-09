// PROTOTYPE - NOT FOR PRODUCTION
// M1 talks (Dex's intro, payback and sunset gate; Sim/Story Conversation): the lines one at a time, then the
// two replies when the talk has a choice, then Dex's answer, then the Sim callback (FinishIntro/FinishGate).
// No camera lock (Opening review F1): walking away or Q drops the talk and the Sim offers it again.
// Input: E/Enter/Space next or confirm, A/D or arrows pick a reply, Q leave. The UiRouter has a Talk layer
// pushed while open (Esc still pauses). Drawn in IMGUI over both HUDs (no UI Toolkit talk view yet).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim.Story;
  using Snow.Sim.Text;

  public sealed class TalkController
  {
    const float LeaveM = 5f;

    GameContext _x;
    Conversation _c;
    Action<int> _done;
    Vector3 _at;
    int _line, _choice;       // _line == Lines.Length: choosing (when HasChoice); _choice 0/1
    bool _replying;
    readonly List<TalkArg> _targs = new List<TalkArg>(4);
    readonly LocArgs _args = new LocArgs(3);
    GUIStyle _style;
    static Texture2D _tex;

    public void Init(GameContext x) { _x = x; }

    public bool Active => _c != null;

    /// <summary>Starts a talk next to <paramref name="at"/>; <paramref name="done"/> gets reply 1 or 2 (0 without
    /// a choice) when it ends normally.</summary>
    public void Start(Conversation c, Vector3 at, Action<int> done)
    {
      if (c == null || c.Lines == null) return;
      _c = c; _done = done; _at = at; _line = 0; _choice = 0; _replying = false;
      _targs.Clear();
      _x.Sim.M1.TalkArgs(c, _targs);
      var o = HudOwner.Current; if (o != null) o.Router.TalkStarted();
      Blip();
    }

    /// <summary>Drops the talk without the callback (walked away, new run).</summary>
    public void Cancel()
    {
      if (_c == null) return;
      _c = null; _done = null;
      var o = HudOwner.Current; if (o != null) o.Router.TalkEnded();
    }

    void Finish()
    {
      var done = _done; int pick = _c.HasChoice ? _choice + 1 : 0;
      Cancel();
      if (done != null) done(pick);
    }

    bool Choosing => _c.HasChoice && !_replying && _line >= _c.Lines.Length;

    /// <summary>Per play frame while active (gameplay input is off).</summary>
    public void TickInput()
    {
      if (_c == null) return;
      Vector3 d = _x.Motor.Pos - _at; d.y = 0;
      if (d.sqrMagnitude > LeaveM * LeaveM || SnowInput.Pressed(K.Q)) { _x.Sfx.Play("uiBack"); Cancel(); return; }
      if (Choosing && (SnowInput.Pressed(K.A) || SnowInput.Pressed(K.D) || SnowInput.Pressed(K.Left) || SnowInput.Pressed(K.Right)
                       || SnowInput.Pressed(K.W) || SnowInput.Pressed(K.S) || SnowInput.Pressed(K.Up) || SnowInput.Pressed(K.Down)))
      { _choice = 1 - _choice; _x.Sfx.Play("uiNav"); }
      if (!(SnowInput.Pressed(K.E) || SnowInput.Pressed(K.Enter) || SnowInput.Pressed(K.Space))) return;
      if (_replying) { _x.Sfx.Play("uiSelect"); Finish(); return; }
      if (Choosing) { _x.Sfx.Play("uiSelect"); _replying = true; Blip(); return; }
      _line++;
      if (_line >= _c.Lines.Length && !_c.HasChoice) { _x.Sfx.Play("uiSelect"); Finish(); return; }
      Blip();
    }

    /// <summary>The speaker's voice blip for a new line (M1-19 part 2: talkBlip, pitch per speaker).</summary>
    void Blip()
    {
      uint h = 2166136261u; string id = _c.Speaker ?? "";
      for (int i = 0; i < id.Length; i++) h = (h ^ id[i]) * 16777619u;  // stable across runs (string.GetHashCode is not)
      _x.Sfx.PlayTalk((int)(h & 0x7fffffff) | 1);
    }

    string LineText(string id)
    {
      _args.Clear();
      for (int i = 0; i < _targs.Count; i++) if (_targs[i].Line == id) _args.Set(_targs[i].Name, _targs[i].Value);
      return Loc.Format(id, _args);
    }

    /// <summary>OnGUI (Play): the speaker, the line or the two replies.</summary>
    public void Draw()
    {
      if (_c == null || Event.current.type != EventType.Repaint) return;
      if (_style == null) { _style = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false }; }
      if (_tex == null) { _tex = new Texture2D(1, 1); _tex.SetPixel(0, 0, Color.white); _tex.Apply(); _tex.hideFlags = HideFlags.HideAndDontSave; }
      float s = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
      float w = 1000 * s, h = 210 * s, x = (Screen.width - w) / 2, y = Screen.height - h - 150 * s;
      Color keep = GUI.color;
      GUI.color = new Color(0.04f, 0.055f, 0.11f, 0.88f); GUI.DrawTexture(new Rect(x, y, w, h), _tex);
      GUI.color = keep;
      _style.fontSize = Mathf.RoundToInt(22 * s); _style.fontStyle = FontStyle.Bold; _style.normal.textColor = Palette.Gold;
      string who = "name." + _c.Speaker;  // loc-ok: id prefix
      GUI.Label(new Rect(x + 24 * s, y + 14 * s, w - 48 * s, 30 * s), Loc.Get(who), _style);
      _style.fontStyle = FontStyle.Normal; _style.fontSize = Mathf.RoundToInt(26 * s); _style.normal.textColor = Color.white;
      Rect body = new Rect(x + 24 * s, y + 52 * s, w - 48 * s, h - 66 * s);
      if (_replying) GUI.Label(body, LineText(_choice == 0 ? _c.ReplyA : _c.ReplyB), _style);
      else if (Choosing)
      {
        for (int i = 0; i < 2; i++)
        {
          _style.normal.textColor = i == _choice ? Palette.Gold : new Color(1, 1, 1, 0.6f);
          _style.fontStyle = i == _choice ? FontStyle.Bold : FontStyle.Normal;  // not colour alone
          GUI.Label(new Rect(body.x + (i == _choice ? 0 : 16 * s), body.y + i * 48 * s, body.width, 44 * s), LineText(i == 0 ? _c.ChoiceA : _c.ChoiceB), _style);
        }
      }
      else GUI.Label(body, LineText(_c.Lines[Mathf.Min(_line, _c.Lines.Length - 1)]), _style);
    }
  }
}
