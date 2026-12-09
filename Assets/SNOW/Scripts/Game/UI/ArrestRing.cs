// PROTOTYPE - NOT FOR PRODUCTION
// M1 arrest ring: while a cop's hands are on you (CopBrain CopIntent.Arrest01, the most advanced cop wins,
// CopDirector.Arrest01) a ring of ticks round the crosshair fills toward the cuffs. Drawn in IMGUI on top of
// both HUDs (the UI Toolkit views have no arrest element yet), with a shape cue as well as colour: lit ticks
// are larger. No text.
using UnityEngine;

namespace Snow.Game
{
  public static class ArrestRing
  {
    const int Ticks = 24;
    const float Radius = 54f, Small = 4f, Big = 7f;
    static Texture2D _tex;

    /// <summary>OnGUI, Play scene. Does nothing while no arrest is in progress.</summary>
    public static void Draw(GameContext x)
    {
      if (x == null || x.Cops == null || x.Sim == null || x.Sim.M1 == null) return;
      float f = Mathf.Clamp01(x.Cops.Arrest01);
      if (f <= 0.001f || Event.current.type != EventType.Repaint) return;
      if (_tex == null) { _tex = new Texture2D(1, 1); _tex.SetPixel(0, 0, Color.white); _tex.Apply(); _tex.hideFlags = HideFlags.HideAndDontSave; }
      float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f) * 1.5f;
      Vector2 c = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
      int lit = Mathf.CeilToInt(f * Ticks);
      Color keep = GUI.color;
      for (int i = 0; i < Ticks; i++)
      {
        float a = (i / (float)Ticks) * Mathf.PI * 2f - Mathf.PI * 0.5f;  // from 12 o'clock, clockwise
        bool on = i < lit;
        float s = (on ? Big : Small) * scale;
        Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Radius * scale;
        GUI.color = on ? Palette.Alert : new Color(1f, 1f, 1f, 0.35f);
        GUI.DrawTexture(new Rect(p.x - s * 0.5f, p.y - s * 0.5f, s, s), _tex);
      }
      GUI.color = keep;
    }
  }
}
