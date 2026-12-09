// PROTOTYPE - NOT FOR PRODUCTION
// W2-09: what every plain controller shares. SnowGame (the composition root) fills it once in Awake;
// controllers read each other through it. No game rules live here: those are in the Sim (SimHost).
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;

  public sealed class GameContext
  {
    public SnowConfig C;
    public Town Town;
    public Sfx Sfx;
    public Camera Cam;
    public Transform World, Dynamic;

    public SimHost Sim;
    public PlayerMotor Motor;
    public PlayerLook Look;
    public CombatController Combat;
    public WeaponFeel Feel;
    public CombatFx Fx;
    public CopDirector Cops;
    public WorldView View;
    public InteractionSystem Interact;
    public HudPresenter Hud;
    public MoodDirector Mood;
    public Autosaver Save;
    public M1Driver M1;
    public StreetController Street;
    public UiDriver Ui;
    public TalkController Talk;
    public SettingsController Settings;

    /// <summary>Cosmetic randomness (spread jitter, flashes, puffs, shells). Never saved.</summary>
    public Pcg32 FxRng;
    /// <summary>Seconds of play/menu time, for animation phases.</summary>
    public TownNavMesh Nav;
    public float T;
    /// <summary>The click that captured the cursor (or focused the window) stays swallowed until released.</summary>
    public bool LockClick;

    public const int IgnoreRaycast = 2;
    public readonly int WorldMask = ~(1 << IgnoreRaycast);

    public float Rng() => FxRng.Next01();

    public bool Locked => Cursor.lockState == CursorLockMode.Locked;

    /// <summary>A fire click this frame that wasn't the click that captured the cursor.</summary>
    public bool FireClick() => !LockClick && SnowInput.FirePressed();

    public bool Blocked(Vector3 p, float r) =>
      Physics.CheckCapsule(p + Vector3.up * (0.3f + r), p + Vector3.up * 1.6f, r, WorldMask, QueryTriggerInteraction.Ignore);

    public bool LineBlocked(Vector3 a, Vector3 b) =>
      Physics.Linecast(a + Vector3.up * 1.5f, b + Vector3.up * 1.5f, WorldMask, QueryTriggerInteraction.Ignore);

    public static V3 ToSim(Vector3 v) => new V3(v.x, v.y, v.z);
    public static Vector3 ToUnity(V3 v) => new Vector3(v.X, v.Y, v.Z);

    /// <summary>Today's money format: "$1,234".</summary>
    public static string Money(long n) => "$" + n.ToString("N0");
    public static string Money(float n) => "$" + Mathf.FloorToInt(n).ToString("N0");
    public static string Clock(int minuteOfDay) => GameClock.FormatHhMm(minuteOfDay);
  }
}
