// PROTOTYPE - NOT FOR PRODUCTION
// SNOW's screen: a clean HUD (crosshair, health, hotbar, compass with the job marker), the
// pull-out phone (Messages, Jobs, Bank, Heat) and the title, pause, summary and end screens.
// Drawn with IMGUI on a 1280x720 virtual canvas so it needs no UI assets yet.
using System.Collections.Generic;
using UnityEngine;

namespace Snow
{
  public partial class SnowGame
  {
    const float VW = 1280, VH = 720;
    static readonly string[] APPS = { "Messages", "Jobs", "Bank", "Heat" };
    GUIStyle style;
    static readonly Color PANEL = new Color(0.04f, 0.055f, 0.094f, 0.45f);

    void OnGUI()
    {
      if (style == null) { style = new GUIStyle(GUI.skin.label); style.richText = false; style.clipping = TextClipping.Overflow; }
      float s = Mathf.Min(Screen.width / VW, Screen.height / VH);
      GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - VW * s) / 2, (Screen.height - VH * s) / 2, 0), Quaternion.identity, new Vector3(s, s, 1));
      switch (scene)
      {
        case Scene.Title: DrawTitle(); break;
        case Scene.Play: DrawHud(); break;
        case Scene.Pause: DrawHud(); Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, 0.5f)); Label("Paused", VW / 2, VH / 2, 52, Color.white, TextAnchor.MiddleCenter, true); Label("P to resume", VW / 2, VH / 2 + 52, 20, new Color(0.8f, 0.8f, 0.8f), TextAnchor.MiddleCenter); break;
        case Scene.Summary: DrawSummary(); break;
        case Scene.Over:
          Fill(new Rect(0, 0, VW, VH), new Color(0.12f, 0, 0, 0.65f));
          Label(endText, VW / 2, VH / 2 - 24, 36, ALERT, TextAnchor.MiddleCenter, true);
          Label("You made it to day " + day + ". R to restart", VW / 2, VH / 2 + 40, 24, new Color(0.93f, 0.93f, 0.93f), TextAnchor.MiddleCenter);
          break;
        case Scene.Results:
          Fill(new Rect(0, 0, VW, VH), new Color(0, 0.08f, 0.16f, 0.7f));
          Label(endText, VW / 2, VH / 2 - 24, 38, GOOD, TextAnchor.MiddleCenter, true);
          Label("Cash left over " + Money(score) + ". Enter to play again", VW / 2, VH / 2 + 40, 24, new Color(0.93f, 0.93f, 0.93f), TextAnchor.MiddleCenter);
          break;
      }
    }

    // ---- drawing helpers ----

    void RR(Rect r, float radius, Color c)
    {
      GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius);
    }
    void Fill(Rect r, Color c) { GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, 0); }
    void Outline(Rect r, float radius, Color c, float width) { GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, width, radius); }

    void Label(string text, float x, float y, int size, Color c, TextAnchor anchor, bool bold = false)
    {
      style.fontSize = size; style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; style.alignment = anchor; style.wordWrap = false;
      style.normal.textColor = c;
      float w = 2000, h = size * 2f;
      float x0 = anchor == TextAnchor.MiddleLeft ? x : anchor == TextAnchor.MiddleRight ? x - w : x - w / 2;
      GUI.Label(new Rect(x0, y - h / 2, w, h), text, style);
    }

    float Wrapped(string text, Rect r, int size, Color c)
    {
      style.fontSize = size; style.fontStyle = FontStyle.Normal; style.alignment = TextAnchor.UpperLeft; style.wordWrap = true;
      style.normal.textColor = c;
      float h = style.CalcHeight(new GUIContent(text), r.width);
      GUI.Label(new Rect(r.x, r.y, r.width, h), text, style);
      return h;
    }

    void Diamond(float x, float y, float size, Color c)
    {
      var m = GUI.matrix;
      GUIUtility.RotateAroundPivot(45, new Vector2(x, y));
      Fill(new Rect(x - size / 2, y - size / 2, size, size), c);
      GUI.matrix = m;
    }

    // ---- HUD ----

    void DrawHud()
    {
      if (damageFlash > 0)
      {
        Color red = new Color(1, 0, 0, 0.35f * damageFlash);
        Fill(new Rect(0, 0, VW, 40), red); Fill(new Rect(0, VH - 40, VW, 40), red); Fill(new Rect(0, 0, 50, VH), red); Fill(new Rect(VW - 50, 0, 50, VH), red);
      }
      if (intensity > 0.5f)
      {
        float k = (intensity - 0.5f) * 2; bool red = ((int)(t * 3)) % 2 == 0;
        Color c = red ? new Color(1, 0.16f, 0.16f, 0.22f * k) : new Color(0.16f, 0.35f, 1, 0.22f * k);
        for (int i = 0; i < 6; i++) Fill(new Rect(red ? i * 40 : VW - (i + 1) * 40, 0, 40, VH), new Color(c.r, c.g, c.b, c.a * (1 - i / 6f)));
        Fill(new Rect(0, 0, VW, VH), new Color(0.05f, 0.06f, 0.1f, 0.12f * intensity));
      }
      var j = ActiveTarget();
      DrawCompass(j);
      if (phoneRaise < 0.5f)
      {
        DrawCrosshair();
        string pr = Prompt(LookTarget());
        if (pr != null) { float w = Mathf.Min(760, pr.Length * 8.2f + 40); RR(new Rect(VW / 2 - w / 2, VH / 2 + 40, w, 32), 12, new Color(0.04f, 0.055f, 0.094f, 0.55f)); Label(pr, VW / 2, VH / 2 + 56, 15, Color.white, TextAnchor.MiddleCenter, true); }
        if (packT > 0) { RR(new Rect(VW / 2 - 100, VH / 2 + 80, 200, 8), 4, new Color(1, 1, 1, 0.2f)); RR(new Rect(VW / 2 - 100, VH / 2 + 80, 200 * packT, 8), 4, Shapes.Hex("#2f7fe0")); }
      }
      DrawHealth(); DrawHotbar(); DrawNotes(); DrawPhone();
      if (wanted) Label("WANTED", 28, 34, 22, new Color(1, 0.3f, 0.3f), TextAnchor.MiddleLeft, true);
      if (searchCop != null) { RR(new Rect(VW / 2 - 230, VH / 2 - 120, 460, 48), 14, new Color(0.16f, 0, 0, 0.75f)); Label("Hands where I can see them. Searching...", VW / 2, VH / 2 - 96, 17, ALERT, TextAnchor.MiddleCenter, true); }
      if (Cursor.lockState != CursorLockMode.Locked && !phoneOpen) Label("Click to look around with the mouse", VW / 2, VH - 112, 13, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter);
    }

    // hit marker timing (seconds): body and head hold then fade; a kill pops from a larger scale and lasts longer
    const float HIT_HOLD = 0.15f, HIT_FADE = 0.10f, KILL_TOTAL = 0.35f, KILL_POP = 0.08f, KILL_POP_SCALE = 1.4f;
    static readonly Color HIT_BODY = new Color(1f, 1f, 1f), HIT_HEAD = new Color(1f, 0.86f, 0.2f), HIT_KILL = new Color(1f, 0.25f, 0.25f);

    void DrawCrosshair()
    {
      Color c = new Color(1, 1, 1, 0.9f);
      if (slot == 0 && aim < 0.5f)
      {
        // the gap is the real spread cone projected to the screen: tan(spread) / tan(vfov / 2) * half the screen height,
        // converted back to the virtual canvas (the canvas is scaled by s)
        float s = Mathf.Min(Screen.width / VW, Screen.height / VH);
        float half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float gap = 3f + Mathf.Tan(CurrentSpread()) / half * (Screen.height * 0.5f) / Mathf.Max(s, 0.0001f);
        Fill(new Rect(VW / 2 + gap, VH / 2 - 1, 8, 2), c); Fill(new Rect(VW / 2 - gap - 8, VH / 2 - 1, 8, 2), c);
        Fill(new Rect(VW / 2 - 1, VH / 2 + gap, 2, 8), c); Fill(new Rect(VW / 2 - 1, VH / 2 - gap - 8, 2, 8), c);
      }
      RR(new Rect(VW / 2 - 2.2f, VH / 2 - 2.2f, 4.4f, 4.4f), 2.2f, new Color(1, 1, 1, 0.95f));
      float total = hitKind == 2 ? KILL_TOTAL : HIT_HOLD + HIT_FADE;
      if (hitT < total)
      {
        float alpha = Mathf.Clamp01((total - hitT) / HIT_FADE);
        float sc = hitKind == 2 ? Mathf.Lerp(KILL_POP_SCALE, 1f, Mathf.Clamp01(hitT / KILL_POP)) : 1f;
        Color baseC = hitKind == 2 ? HIT_KILL : hitKind == 1 ? HIT_HEAD : HIT_BODY;
        Color hc = new Color(baseC.r, baseC.g, baseC.b, alpha);
        float inner = 8f * sc, len = 8f * sc, w = 2f * (hitKind == 2 ? 1.25f : 1f);
        var m = GUI.matrix; GUIUtility.RotateAroundPivot(45, new Vector2(VW / 2, VH / 2));
        Fill(new Rect(VW / 2 + inner, VH / 2 - w / 2, len, w), hc); Fill(new Rect(VW / 2 - inner - len, VH / 2 - w / 2, len, w), hc);
        Fill(new Rect(VW / 2 - w / 2, VH / 2 + inner, w, len), hc); Fill(new Rect(VW / 2 - w / 2, VH / 2 - inner - len, w, len), hc);
        GUI.matrix = m;
      }
    }

    void DrawCompass(Job j)
    {
      float cw = 520, cx = VW / 2, y = 26;
      RR(new Rect(cx - cw / 2, y - 14, cw, 30), 15, PANEL);
      GUI.BeginGroup(new Rect(cx - cw / 2 + 8, y - 16, cw - 16, 36));
      float ox = -(cx - cw / 2 + 8), oy = -(y - 16);
      float heading = yaw, pxPerRad = cw / (Mathf.PI * 0.9f);
      for (float a = -Mathf.PI; a < Mathf.PI; a += Mathf.PI / 12)
      {
        float rel = Mathf.DeltaAngle(heading * Mathf.Rad2Deg, a * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        Fill(new Rect(cx + rel * pxPerRad - 1 + ox, y - 2 + oy, 2, 6), new Color(1, 1, 1, 0.45f));
      }
      // north is away from the beach (-z)
      string[] names = { "N", "E", "S", "W" }; float[] angs = { Mathf.PI, Mathf.PI / 2, 0, -Mathf.PI / 2 };
      for (int i = 0; i < 4; i++)
      {
        float rel = Mathf.DeltaAngle(heading * Mathf.Rad2Deg, angs[i] * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        Label(names[i], cx + rel * pxPerRad + ox, y + 1 + oy, 15, i == 0 ? GOLD : Color.white, TextAnchor.MiddleCenter, true);
      }
      foreach (var o in orders) if ("order" + o.id != activeJob) CompassMark(o.drop.pos, new Color(1, 0.44f, 0.66f, 0.85f), 8, heading, cw, cx + ox, y + oy);
      foreach (var c in cops) if (c.mode == "hostile" || c.mode == "search") CompassMark(c.pos, new Color(1, 0.3f, 0.3f), 7, heading, cw, cx + ox, y + oy);
      if (j != null) CompassMark(j.target, GOLD, 13, heading, cw, cx + ox, y + oy);
      GUI.EndGroup();
      if (j != null) { float d = Vector3.Distance(new Vector3(j.target.x, 0, j.target.z), new Vector3(pos.x, 0, pos.z)); Label(j.title + "  ·  " + Mathf.RoundToInt(d) + " m", cx, y + 30, 14, GOLD, TextAnchor.MiddleCenter, true); }
    }

    void CompassMark(Vector3 target, Color c, float size, float heading, float cw, float cx, float y)
    {
      float ang = Mathf.Atan2(target.x - pos.x, target.z - pos.z);
      float rel = Mathf.DeltaAngle(heading * Mathf.Rad2Deg, ang * Mathf.Rad2Deg) * Mathf.Deg2Rad;
      float x = cx + Mathf.Clamp(rel / (Mathf.PI * 0.45f), -1, 1) * (cw / 2 - 18);
      Diamond(x, y + 1, size, c);
    }

    void DrawHotbar()
    {
      int n = 5; float sw = 62, gap = 8, x0 = VW / 2 - (n * sw + (n - 1) * gap) / 2, y = VH - 78;
      string[] counts = { reloadT > 0 ? "reload" : ammo.ToString(), "", invCans > 0 ? (invCans / (float)C.cansPerBrick).ToString("0.0") : "", invPacks.Count > 0 ? invPacks.Count.ToString() : "", Money(dirty + clean) };
      for (int k = 0; k < n; k++)
      {
        float x = x0 + k * (sw + gap); bool sel = k == slot;
        var r = new Rect(x, y, sw, sw);
        RR(r, 10, sel ? new Color(1, 1, 1, 0.28f) : PANEL);
        if (sel) Outline(r, 10, GOLD, 2);
        SlotIcon(k, x + sw / 2, y + sw / 2 - 4);
        Label((k + 1).ToString(), x + 9, y + 11, 11, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleCenter, true);
        if (counts[k] != "") Label(counts[k], x + sw / 2, y + sw - 10, k == 4 ? 11 : 13, Color.white, TextAnchor.MiddleCenter, true);
      }
      float px = x0 + n * (sw + gap) + 12;
      RR(new Rect(px, y + 10, 46, 46), 10, PANEL);
      RR(new Rect(px + 15, y + 17, 16, 28), 4, Shapes.Hex("#dfe6f2")); RR(new Rect(px + 17, y + 20, 12, 20), 2, Shapes.Hex("#2a3550"));
      Label("Tab", px + 23, y + 66, 11, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter, true);
      if (unread > 0) { RR(new Rect(px + 33, y + 4, 18, 18), 9, Shapes.Hex("#ff4d6d")); Label(unread.ToString(), px + 42, y + 13, 11, Color.white, TextAnchor.MiddleCenter, true); }
    }

    void SlotIcon(int k, float x, float y)
    {
      switch (k)
      {
        case 0: RR(new Rect(x - 16, y - 8, 28, 9), 3, Shapes.Hex("#3a4050")); RR(new Rect(x - 6, y - 2, 9, 16), 3, Shapes.Hex("#ff8a3d")); break;
        case 1: RR(new Rect(x - 13, y - 9, 26, 18), 8, Shapes.Hex("#f2c49b")); for (int i = -1; i < 2; i++) Fill(new Rect(x + i * 7, y - 9, 1.5f, 8), Shapes.Hex("#c9946a")); break;
        case 2: RR(new Rect(x - 14, y - 8, 28, 16), 3, Shapes.Hex("#f4f4f4")); Fill(new Rect(x - 14, y - 2, 28, 3), Shapes.Hex("#c8c8c8")); break;
        case 3:
          RR(new Rect(x - 15, y - 9, 30, 18), 3, Shapes.Hex("#1d559c"));
          for (int i = 0; i < 6; i++) RR(new Rect(x - 12 + (i % 3) * 9, y - 6 + (i / 3) * 7, 6, 6), 3, i < 3 ? Shapes.Hex("#ff6fa8") : Shapes.Hex("#d6dde6"));
          break;
        case 4: RR(new Rect(x - 15, y - 8, 30, 16), 3, Shapes.Hex("#6fcf6f")); Outline(new Rect(x - 5, y - 5, 10, 10), 5, Shapes.Hex("#3f9a3f"), 2); break;
      }
    }

    void DrawHealth()
    {
      float h = Mathf.Max(0, health / C.health), x = 28, y = VH - 46;
      RR(new Rect(x - 6, y - 14, 220, 32), 12, PANEL);
      RR(new Rect(x, y - 7, 9, 9), 4.5f, Shapes.Hex("#ff5d73")); RR(new Rect(x + 7, y - 7, 9, 9), 4.5f, Shapes.Hex("#ff5d73"));
      Diamond(x + 8, y + 1, 10, Shapes.Hex("#ff5d73"));
      RR(new Rect(x + 28, y - 5, 170, 10), 5, new Color(1, 1, 1, 0.18f));
      if (h > 0.01f) RR(new Rect(x + 28, y - 5, 170 * h, 10), 5, h < 0.35f ? new Color(1, 0.3f, 0.3f) : Shapes.Hex("#7ef0a0"));
    }

    void DrawNotes()
    {
      float y = 96;
      foreach (var n in notes)
      {
        float a = Mathf.Min(1, n.t * 2), w = Mathf.Min(460, n.msg.Length * 8 + 40);
        RR(new Rect(VW - w - 20, y - 15, w, 30), 10, new Color(0.04f, 0.055f, 0.094f, 0.6f * a));
        Label(n.msg, VW - 34, y, 14, new Color(n.color.r, n.color.g, n.color.b, a), TextAnchor.MiddleRight, true);
        y += 36;
      }
    }

    void DrawPhone()
    {
      float r = phoneRaise; if (r < 0.02f) return;
      float pw = 330, ph = 560, x = VW - pw - 70, y = VH - ph * r + 40 * (1 - r) - 10;
      RR(new Rect(x + 60, y + ph - 40, 240, 200), 100, Shapes.Hex("#f2c49b"));
      RR(new Rect(x - 10, y - 10, pw + 20, ph + 20), 40, Shapes.Hex("#14161d"));
      RR(new Rect(x, y, pw, ph), 32, Shapes.Hex("#0d1220"));
      RR(new Rect(x + pw / 2 - 40, y + 10, 80, 18), 9, Shapes.Hex("#14161d"));
      Label(Fmt(hour), x + 34, y + 20, 13, Color.white, TextAnchor.MiddleLeft, true);
      Label("Day " + day, x + pw - 30, y + 20, 13, Color.white, TextAnchor.MiddleRight, true);
      float tw = (pw - 24) / APPS.Length;
      for (int i = 0; i < APPS.Length; i++)
      {
        bool sel = i == phoneApp;
        RR(new Rect(x + 12 + i * tw, y + 42, tw - 6, 34), 12, sel ? Shapes.Hex("#2f7fe0") : Shapes.Hex("#1b2236"));
        Label(APPS[i], x + 12 + i * tw + (tw - 6) / 2, y + 59, 13, sel ? Color.white : Shapes.Hex("#9fb0d0"), TextAnchor.MiddleCenter, true);
      }
      float cx = x + 18, top = y + 96, cw = pw - 36, yy = top, bottom = y + ph - 44;
      Color sub = Shapes.Hex("#a9b5cf"), card = Shapes.Hex("#1b2236");
      if (phoneApp == 0)
      {
        foreach (var m in texts)
        {
          style.fontSize = 13; style.wordWrap = true;
          float th = style.CalcHeight(new GUIContent(m.msg), cw - 24), bh = 30 + th;
          if (yy + bh > bottom) break;
          bool vince = m.from == "Vince", cop = m.from == "Pike" || m.from == "Scanner";
          RR(new Rect(cx, yy, cw, bh), 14, vince ? Shapes.Hex("#3a1f26") : cop ? Shapes.Hex("#1f2a46") : Shapes.Hex("#202a3d"));
          Label(m.from, cx + 12, yy + 14, 13, vince ? Shapes.Hex("#ff9a8a") : cop ? Shapes.Hex("#8fb4ff") : GOLD, TextAnchor.MiddleLeft, true);
          Label("day " + m.day + " " + m.time, cx + cw - 12, yy + 14, 11, Shapes.Hex("#7f8aa6"), TextAnchor.MiddleRight);
          Wrapped(m.msg, new Rect(cx + 12, yy + 24, cw - 24, th), 13, Shapes.Hex("#e6ebf5"));
          yy += bh + 8;
        }
      }
      else if (phoneApp == 1)
      {
        var J = Jobs(); phoneSel = Mathf.Min(phoneSel, Mathf.Max(0, J.Count - 1));
        for (int i = 0; i < J.Count && yy + 54 <= bottom; i++)
        {
          var jb = J[i]; bool sel = i == phoneSel, act = jb.id == activeJob;
          RR(new Rect(cx, yy, cw, 54), 14, sel ? Shapes.Hex("#2a3a5e") : card);
          if (act) RR(new Rect(cx, yy, 6, 54), 3, GOLD);
          Label(jb.title, cx + 16, yy + 18, 14, jb.hot ? ALERT : Color.white, TextAnchor.MiddleLeft, true);
          Label(jb.sub, cx + 16, yy + 38, 12, sub, TextAnchor.MiddleLeft);
          if (act) Label("ACTIVE", cx + cw - 12, yy + 18, 11, GOLD, TextAnchor.MiddleRight, true);
          yy += 62;
        }
        Label("Up / Down, Enter or click: set the job the compass follows", x + pw / 2, y + ph - 30, 11, Shapes.Hex("#7f8aa6"), TextAnchor.MiddleCenter);
      }
      else if (phoneApp == 2)
      {
        var rows = new List<string[]>();
        rows.Add(new[] { "Dirty cash", Money(dirty), "#ffe36e" }); rows.Add(new[] { "Clean cash", Money(clean), "#9ff59a" });
        rows.Add(new[] { "Debt left", Money(DebtTotal() - debtPaid), "#ff9a8a" });
        int nd; float amt; if (NextDebt(day, out nd, out amt)) rows.Add(new[] { "Next payment", Money(amt) + " · day " + nd, "#ffffff" });
        rows.Add(new[] { "Bag", invCans + " cans · " + invPacks.Count + "/" + C.carryPacks + " packs", "#ffffff" });
        rows.Add(new[] { "Reputation", rep.ToString(), "#ffffff" });
        if (dealer.hired) rows.Add(new[] { "Dex", dealer.jailed ? "in jail" : dealer.stock.Count + " packs · " + Money(dealer.box), "#c9a6ff" });
        foreach (var row in rows)
        {
          RR(new Rect(cx, yy, cw, 44), 12, card);
          Label(row[0], cx + 14, yy + 22, 13, sub, TextAnchor.MiddleLeft);
          Label(row[1], cx + cw - 14, yy + 22, 15, Shapes.Hex(row[2]), TextAnchor.MiddleRight, true);
          yy += 52;
        }
      }
      else
      {
        Bar(cx, ref yy, cw, "Street suspicion", susp / 100, wanted ? new Color(1, 0.3f, 0.3f) : Shapes.Hex("#ffb347"), wanted ? "WANTED" : Mathf.RoundToInt(susp) + "%");
        foreach (var id in new[] { "motel", "garage" })
        {
          var sh = stash[id]; if (!sh.owned) continue;
          Bar(cx, ref yy, cw, (id == "motel" ? "Motel" : "Garage") + " stash heat", sh.heat / C.raidLine, Shapes.Hex("#ff6f6f"), sh.cans + " cans · " + sh.packs.Count + " packs");
        }
        Label("Strikes " + strikes + " / " + C.strikes, cx + 14, yy + 14, 14, strikes > 0 ? Shapes.Hex("#ff9a8a") : Color.white, TextAnchor.MiddleLeft, true);
        if (raid != null) Label("Raid on the " + raid.stash + " at " + Fmt(raid.at), cx + 14, yy + 40, 14, ALERT, TextAnchor.MiddleLeft, true);
        if (!bribed) Label("Officer Pike takes " + Money(C.bribePrice) + " clean to lose files", cx + 14, yy + 66, 12, sub, TextAnchor.MiddleLeft);
      }
      Label("Q / E: apps   Tab: put away", x + pw / 2, y + ph - 12, 11, Shapes.Hex("#7f8aa6"), TextAnchor.MiddleCenter);
    }

    void Bar(float cx, ref float yy, float cw, string title, float v, Color c, string right)
    {
      RR(new Rect(cx, yy, cw, 62), 12, Shapes.Hex("#1b2236"));
      Label(title, cx + 14, yy + 18, 13, Color.white, TextAnchor.MiddleLeft, true);
      Label(right, cx + cw - 14, yy + 18, 12, Shapes.Hex("#a9b5cf"), TextAnchor.MiddleRight);
      RR(new Rect(cx + 14, yy + 36, cw - 28, 12), 6, new Color(1, 1, 1, 0.12f));
      if (v > 0.01f) RR(new Rect(cx + 14, yy + 36, (cw - 28) * Mathf.Min(1, v), 12), 6, c);
      yy += 70;
    }

    // ---- screens ----

    void Logo(float x, float y, float size)
    {
      // a snowy peak: white body with a blue cap
      Diamond(x, y + size * 0.3f, size * 1.25f, Shapes.Hex("#eaf7ff"));
      Fill(new Rect(x - size, y + size * 0.3f, size * 2, size), new Color(0, 0, 0, 0));
      Diamond(x, y - size * 0.3f, size * 0.5f, Shapes.Hex("#2f7fe0"));
    }

    void DrawTitle()
    {
      Fill(new Rect(0, 0, VW, VH), new Color(0.04f, 0.055f, 0.11f, 0.35f));
      Logo(VW / 2, 110, 40);
      Label("SNOW", VW / 2, 220, 110, Shapes.Hex("#eaf7ff"), TextAnchor.MiddleCenter, true);
      Label("Every six-pack has a secret.", VW / 2, 290, 24, Color.white, TextAnchor.MiddleCenter, true);
      RR(new Rect(VW / 2 - 430, 340, 860, 230), 18, new Color(0.04f, 0.055f, 0.11f, 0.75f));
      string[] lines = {
        "Mouse: look (click to lock)   WASD: move   Shift: sprint   Space: jump   C: crouch",
        "Left click: shoot / punch   R: reload   1-6: inventory   E: interact   Hold F: pack at a bench",
        "Tab: pull out your phone (Q / E: apps, Up / Down + Enter: set the job)",
        "P: pause   M: mute" };
      for (int i = 0; i < lines.Length; i++) Label(lines[i], VW / 2, 378 + i * 38, 17, Shapes.Hex("#e6ebf5"), TextAnchor.MiddleCenter);
      Label("Pay Vince " + Money(DebtTotal()) + " in " + C.days + " days. Don't get busted.", VW / 2, 540, 18, GOLD, TextAnchor.MiddleCenter, true);
      Label("Press Enter to start", VW / 2, 640, 28, Color.white, TextAnchor.MiddleCenter, true);
    }

    void DrawSummary()
    {
      var st = summaryStats;
      RR(new Rect(VW / 2 - 330, 60, 660, 600), 18, new Color(0.04f, 0.055f, 0.11f, 0.85f));
      Label("End of day " + summaryDay, VW / 2, 150, 40, Color.white, TextAnchor.MiddleCenter, true);
      string[,] rows = {
        { "Packs sold", st.sold + (st.dealer > 0 ? " (" + st.dealer + " by Dex)" : "") }, { "Earned (dirty)", Money(st.earned) },
        { "Laundered", Money(st.laundered) }, { "Spent", Money(st.spent) }, { "Packs seized", st.seized.ToString() },
        { "Paid to Vince", summaryDue > 0 ? Money(summaryDue) : "nothing due" }, { "Cash now", Money(dirty) + " dirty, " + Money(clean) + " clean" },
        { "Debt left", Money(DebtTotal() - debtPaid) } };
      for (int i = 0; i < rows.GetLength(0); i++)
      {
        Label(rows[i, 0], VW / 2 - 20, 232 + i * 40, 21, Shapes.Hex("#aab3c7"), TextAnchor.MiddleRight);
        Label(rows[i, 1], VW / 2 + 20, 232 + i * 40, 21, Color.white, TextAnchor.MiddleLeft, true);
      }
      int nd; float amt;
      Label(NextDebt(summaryDay + 1, out nd, out amt) ? "Next: " + Money(amt) + " due on day " + nd : "No more payments", VW / 2, 580, 21, GOLD, TextAnchor.MiddleCenter, true);
      Label("Stash heat cools overnight. Enter for the next day.", VW / 2, 625, 18, Shapes.Hex("#cfd6e6"), TextAnchor.MiddleCenter);
    }
  }
}
