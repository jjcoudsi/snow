// PROTOTYPE - NOT FOR PRODUCTION
// Unity-side view types for SNOW: interaction spots, drops, HUD notes and timed effects.
// W2-09 review (lead-programmer): the old run-state types (Stash, Order, Job, Cop, Raid, Dealer, Text,
// DayStats) are gone; that state lives in the Sim (Snow.Sim.*) now.
using UnityEngine;

namespace Snow
{
  public class Spot
  {
    public string id, kind, name; public Vector3 pos; public float y = 1.5f;
    public Person model; public Transform cans;
  }

  public class Drop { public string id, name; public Vector3 pos; }

  public class Note { public string msg; public Color color; public float t; }

  public class Effect
  {
    public GameObject go; public float t; public Vector3 vel; public bool physics;
    public LineRenderer line; public Vector3 from, to; public float travelled;  // a moving tracer streak when line is set
  }
}
